using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using TaxSummary.Application.DTOs.Reporting;

namespace TaxSummary.Infrastructure.Services.Reporting;

/// <summary>
/// Pure multi-dimensional pivot aggregation & cross-tab matrix assembly engine.
/// Supports multi-level row hierarchies with subtotals, column cross-tabs with overflow bucketing,
/// accurate weighted averages &amp; CountDistinct rollups, Shamsi date grouping, and Show-Values-As percentages.
/// </summary>
public static class PivotMatrixBuilder
{
    public const string EmptyLabel = "(خالی)";
    public const string OtherBucketKey = "__OTHER__";
    public const string OtherBucketLabel = "سایر مقادیر";
    public const string RowCountFieldName = "_row_count";
    public const string KeySeparator = "\u001F";

    private sealed class CellAccumulator
    {
        public long RecordCount { get; set; }
        public Dictionary<string, PivotMetricAggregateDto> Metrics { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class RawMeasureState
    {
        public long Count { get; set; }
        public decimal Sum { get; set; }
        public decimal? Min { get; set; }
        public decimal? Max { get; set; }
        public HashSet<string>? DistinctValues { get; set; }
        public decimal SumForAvg { get; set; }
        public long CountForAvg { get; set; }
    }

    public static string GetMeasureKey(int index) => $"m_{index}";

    public static string ResolveDimensionLabel(ReportColumnMetadataDto col, string? dateGranularity)
    {
        var baseLabel = string.IsNullOrWhiteSpace(col.PersianLabel) ? col.FieldName : col.PersianLabel.Trim();
        return dateGranularity?.ToLowerInvariant() switch
        {
            "year" => $"{baseLabel} (سال)",
            "yearmonth" => $"{baseLabel} (سال و ماه)",
            _ => baseLabel
        };
    }

    public static string ResolveMeasureLabel(PivotValueSpecDto spec, ReportColumnMetadataDto? col)
    {
        var baseName = !string.IsNullOrWhiteSpace(spec.CustomLabel)
            ? spec.CustomLabel.Trim()
            : spec.FieldName.Equals(RowCountFieldName, StringComparison.OrdinalIgnoreCase)
                ? "تعداد رکورد"
                : (string.IsNullOrWhiteSpace(col?.PersianLabel) ? spec.FieldName : col.PersianLabel.Trim());

        string aggText;
        if (!string.IsNullOrWhiteSpace(spec.CustomLabel))
        {
            aggText = baseName;
        }
        else if (spec.FieldName.Equals(RowCountFieldName, StringComparison.OrdinalIgnoreCase) &&
                 spec.Aggregation.Equals("Count", StringComparison.OrdinalIgnoreCase))
        {
            aggText = "تعداد رکورد";
        }
        else
        {
            var prefix = spec.Aggregation.ToLowerInvariant() switch
            {
                "count" => "تعداد",
                "countdistinct" => "تعداد یکتا",
                "sum" => "مجموع",
                "average" => "میانگین",
                "min" => "حداقل",
                "max" => "حداکثر",
                _ => spec.Aggregation
            };
            aggText = $"{prefix} {baseName}";
        }

        return spec.ShowAs?.ToLowerInvariant() switch
        {
            "percentofgrandtotal" => $"{aggText} (٪ کل)",
            "percentofrowtotal" => $"{aggText} (٪ سطر)",
            "percentofcolumntotal" => $"{aggText} (٪ ستون)",
            _ => aggText
        };
    }

    public static string NormalizeDimensionKey(object? rawVal, string? dataType, string? dateGranularity)
    {
        if (rawVal == null || rawVal == DBNull.Value)
            return EmptyLabel;

        string str;
        if (rawVal is DateTime dt)
        {
            str = CustomDatasetFieldHelper.FormatTypedValue(dt, "date")?.ToString() ?? string.Empty;
        }
        else if (rawVal is DateTimeOffset dto)
        {
            str = CustomDatasetFieldHelper.FormatTypedValue(dto, "date")?.ToString() ?? string.Empty;
        }
        else if (rawVal is DateOnly dateOnly)
        {
            str = CustomDatasetFieldHelper.FormatTypedValue(dateOnly, "date")?.ToString() ?? string.Empty;
        }
        else if (rawVal is bool b)
        {
            str = b ? "بله" : "خیر";
        }
        else
        {
            str = rawVal.ToString()?.Trim() ?? string.Empty;
        }

        if (string.IsNullOrWhiteSpace(str) || str == "-")
            return EmptyLabel;

        var gran = dateGranularity?.Trim().ToLowerInvariant();
        if (gran is "year" or "yearmonth")
        {
            return ExtractShamsiDateBucket(str, gran);
        }

        return str;
    }

    public static string ExtractShamsiDateBucket(string rawDateStr, string granularity)
    {
        var normalized = CustomDatasetFieldHelper.ToEnglishDigits(rawDateStr).Replace('-', '/').Trim();
        // Drop any time portion after whitespace or 'T'
        var spaceIdx = normalized.IndexOfAny(new[] { ' ', 'T' });
        if (spaceIdx > 0)
            normalized = normalized[..spaceIdx];

        var parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2 && parts[0].Length == 4)
        {
            if (granularity == "year")
                return parts[0];

            var month = parts[1].PadLeft(2, '0');
            if (month.Length > 2) month = month[..2];
            return $"{parts[0]}/{month}";
        }

        if (granularity == "year" && normalized.Length >= 4)
            return normalized[..4];
        if (granularity == "yearmonth" && normalized.Length >= 7)
            return normalized[..7];

        return string.IsNullOrWhiteSpace(normalized) ? EmptyLabel : normalized;
    }

    public static bool MatchesPivotFilter(
        object? rawVal,
        PivotFilterConditionDto filter,
        string? columnDataType)
    {
        var key = NormalizeDimensionKey(rawVal, columnDataType, filter.DateGranularity);
        if (key == EmptyLabel)
            return filter.IncludeNullOrEmpty;

        if (filter.SelectedValues == null || filter.SelectedValues.Count == 0)
            return true;

        foreach (var candidate in filter.SelectedValues)
        {
            if (string.Equals(candidate?.Trim(), key, StringComparison.OrdinalIgnoreCase))
                return true;

            if (string.Equals(candidate?.Trim(), EmptyLabel, StringComparison.OrdinalIgnoreCase) && key == EmptyLabel)
                return true;
        }

        return false;
    }

    public static PivotGroupedDataPayloadDto AggregateRawRows(
        List<Dictionary<string, object?>> rawRows,
        PivotQueryRequestDto request,
        List<ReportColumnMetadataDto> columns)
    {
        var colLookup = columns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);

        IEnumerable<Dictionary<string, object?>> filtered = rawRows;

        if (request.PivotFilters != null && request.PivotFilters.Count > 0)
        {
            foreach (var pf in request.PivotFilters)
            {
                if (string.IsNullOrWhiteSpace(pf.FieldName) || !colLookup.TryGetValue(pf.FieldName, out var fCol))
                    continue;

                if ((pf.SelectedValues == null || pf.SelectedValues.Count == 0) && pf.IncludeNullOrEmpty)
                    continue;

                var localFilter = pf;
                var localCol = fCol;
                filtered = filtered.Where(r =>
                {
                    r.TryGetValue(localCol.FieldName, out var val);
                    return MatchesPivotFilter(val, localFilter, localCol.DataType);
                });
            }
        }

        var filteredList = filtered as List<Dictionary<string, object?>> ?? filtered.ToList();
        var rowDims = request.RowFields ?? new List<PivotDimensionSpecDto>();
        var colDims = request.ColumnFields ?? new List<PivotDimensionSpecDto>();
        var valSpecs = request.ValueFields ?? new List<PivotValueSpecDto>();

        var hasCountDistinct = valSpecs.Any(v => v.Aggregation.Equals("CountDistinct", StringComparison.OrdinalIgnoreCase));

        var detailMap = new Dictionary<string, (List<string> RowKeys, List<string> ColKeys, long Count, Dictionary<string, RawMeasureState> Measures)>(StringComparer.Ordinal);
        var rowRollupMap = new Dictionary<string, Dictionary<string, RawMeasureState>>(StringComparer.Ordinal);
        var colRollupMap = new Dictionary<string, Dictionary<string, RawMeasureState>>(StringComparer.Ordinal);
        var grandRollup = CreateMeasureStateDict(valSpecs);

        foreach (var row in filteredList)
        {
            var rKeys = new List<string>(rowDims.Count);
            foreach (var rd in rowDims)
            {
                colLookup.TryGetValue(rd.FieldName, out var colMeta);
                row.TryGetValue(rd.FieldName, out var val);
                rKeys.Add(NormalizeDimensionKey(val, colMeta?.DataType, rd.DateGranularity));
            }

            var cKeys = new List<string>(colDims.Count);
            foreach (var cd in colDims)
            {
                colLookup.TryGetValue(cd.FieldName, out var colMeta);
                row.TryGetValue(cd.FieldName, out var val);
                cKeys.Add(NormalizeDimensionKey(val, colMeta?.DataType, cd.DateGranularity));
            }

            var detailKey = $"{string.Join(KeySeparator, rKeys)}\u001E{string.Join(KeySeparator, cKeys)}";
            if (!detailMap.TryGetValue(detailKey, out var entry))
            {
                entry = (rKeys, cKeys, 0L, CreateMeasureStateDict(valSpecs));
                detailMap[detailKey] = entry;
            }
            entry = (entry.RowKeys, entry.ColKeys, entry.Count + 1, entry.Measures);
            detailMap[detailKey] = entry;

            AccumulateRowMeasures(entry.Measures, row, valSpecs);

            if (hasCountDistinct)
            {
                AccumulateRowMeasures(grandRollup, row, valSpecs);

                for (int lvl = 0; lvl < rKeys.Count; lvl++)
                {
                    var prefixKey = string.Join(KeySeparator, rKeys.Take(lvl + 1));
                    if (!rowRollupMap.TryGetValue(prefixKey, out var rr))
                    {
                        rr = CreateMeasureStateDict(valSpecs);
                        rowRollupMap[prefixKey] = rr;
                    }
                    AccumulateRowMeasures(rr, row, valSpecs);
                }

                if (cKeys.Count > 0)
                {
                    var colKey = string.Join(KeySeparator, cKeys);
                    if (!colRollupMap.TryGetValue(colKey, out var cr))
                    {
                        cr = CreateMeasureStateDict(valSpecs);
                        colRollupMap[colKey] = cr;
                    }
                    AccumulateRowMeasures(cr, row, valSpecs);
                }
            }
        }

        var payload = new PivotGroupedDataPayloadDto
        {
            TotalSourceRowCount = filteredList.Count,
            DetailRows = detailMap.Values.Select(v => new PivotGroupedRowInputDto
            {
                RowKeys = v.RowKeys,
                ColumnKeys = v.ColKeys,
                RecordCount = v.Count,
                Values = FinalizeMeasureStates(v.Measures, valSpecs)
            }).ToList()
        };

        if (hasCountDistinct)
        {
            payload.GrandTotalRollups = FinalizeMeasureValuesOnly(grandRollup, valSpecs);
            foreach (var (pk, states) in rowRollupMap)
                payload.RowSubtotalRollups[pk] = FinalizeMeasureValuesOnly(states, valSpecs);
            foreach (var (ck, states) in colRollupMap)
                payload.ColumnTotalRollups[ck] = FinalizeMeasureValuesOnly(states, valSpecs);
        }

        return payload;
    }

    public static PivotExecutionResultDto BuildMatrix(
        PivotGroupedDataPayloadDto payload,
        PivotQueryRequestDto request,
        List<ReportColumnMetadataDto> columns,
        string reportCode,
        string reportTitle,
        string sourceKind,
        long durationMs)
    {
        var colLookup = columns.ToDictionary(c => c.FieldName, c => c, StringComparer.OrdinalIgnoreCase);
        var rowDims = request.RowFields ?? new List<PivotDimensionSpecDto>();
        var colDims = request.ColumnFields ?? new List<PivotDimensionSpecDto>();
        var valSpecs = request.ValueFields ?? new List<PivotValueSpecDto>();

        var result = new PivotExecutionResultDto
        {
            ReportCode = reportCode,
            ReportTitle = reportTitle,
            SourceKind = sourceKind,
            ExecutedAt = DateTime.UtcNow,
            QueryDurationMs = durationMs,
            TotalSourceRowCount = payload.TotalSourceRowCount
        };

        foreach (var rd in rowDims)
        {
            if (colLookup.TryGetValue(rd.FieldName, out var meta))
            {
                result.RowDimensions.Add(new PivotDimensionMetaDto
                {
                    FieldName = meta.FieldName,
                    PersianLabel = ResolveDimensionLabel(meta, rd.DateGranularity),
                    DataType = meta.DataType,
                    DateGranularity = rd.DateGranularity
                });
            }
        }

        foreach (var cd in colDims)
        {
            if (colLookup.TryGetValue(cd.FieldName, out var meta))
            {
                result.ColumnDimensions.Add(new PivotDimensionMetaDto
                {
                    FieldName = meta.FieldName,
                    PersianLabel = ResolveDimensionLabel(meta, cd.DateGranularity),
                    DataType = meta.DataType,
                    DateGranularity = cd.DateGranularity
                });
            }
        }

        for (int i = 0; i < valSpecs.Count; i++)
        {
            var vs = valSpecs[i];
            colLookup.TryGetValue(vs.FieldName, out var meta);
            var isCountAgg = vs.Aggregation.Equals("Count", StringComparison.OrdinalIgnoreCase) ||
                             vs.Aggregation.Equals("CountDistinct", StringComparison.OrdinalIgnoreCase);
            var isShowPercent = !string.IsNullOrWhiteSpace(vs.ShowAs) &&
                                !vs.ShowAs.Equals("Value", StringComparison.OrdinalIgnoreCase);

            result.Measures.Add(new PivotMeasureMetaDto
            {
                Key = GetMeasureKey(i),
                FieldName = vs.FieldName,
                PersianLabel = ResolveMeasureLabel(vs, meta),
                Aggregation = vs.Aggregation,
                DataType = isShowPercent ? "percent" : (isCountAgg ? "number" : (meta?.DataType ?? "number")),
                ShowAs = string.IsNullOrWhiteSpace(vs.ShowAs) ? "Value" : vs.ShowAs
            });
        }

        // 1. Merge normalized detail rows (handles date granularity normalization or case trimming duplicates)
        var mergedCells = new Dictionary<string, (List<string> RowKeys, List<string> ColKeys, CellAccumulator Acc)>(StringComparer.Ordinal);
        foreach (var item in payload.DetailRows)
        {
            var rKeys = new List<string>(rowDims.Count);
            for (int i = 0; i < rowDims.Count; i++)
            {
                var raw = i < item.RowKeys.Count ? item.RowKeys[i] : null;
                colLookup.TryGetValue(rowDims[i].FieldName, out var meta);
                rKeys.Add(NormalizeDimensionKey(raw, meta?.DataType, rowDims[i].DateGranularity));
            }

            var cKeys = new List<string>(colDims.Count);
            for (int i = 0; i < colDims.Count; i++)
            {
                var raw = i < item.ColumnKeys.Count ? item.ColumnKeys[i] : null;
                colLookup.TryGetValue(colDims[i].FieldName, out var meta);
                cKeys.Add(NormalizeDimensionKey(raw, meta?.DataType, colDims[i].DateGranularity));
            }

            var mKey = $"{string.Join(KeySeparator, rKeys)}\u001E{string.Join(KeySeparator, cKeys)}";
            if (!mergedCells.TryGetValue(mKey, out var slot))
            {
                slot = (rKeys, cKeys, new CellAccumulator());
                mergedCells[mKey] = slot;
            }

            slot.Acc.RecordCount += item.RecordCount;
            MergeMetricDict(slot.Acc.Metrics, item.Values, valSpecs);
        }

        // 2. Build Column Buckets and handle MaxColumnBuckets truncation / "Other" bucket
        var primaryMeasureKey = GetMeasureKey(0);
        var primaryMeasureAgg = valSpecs[0].Aggregation;

        var rawBucketMap = new Dictionary<string, (List<string> Keys, CellAccumulator Acc)>(StringComparer.Ordinal);
        if (colDims.Count > 0)
        {
            foreach (var slot in mergedCells.Values)
            {
                var bk = string.Join(KeySeparator, slot.ColKeys);
                if (!rawBucketMap.TryGetValue(bk, out var bEntry))
                {
                    bEntry = (slot.ColKeys, new CellAccumulator());
                    rawBucketMap[bk] = bEntry;
                }
                bEntry.Acc.RecordCount += slot.Acc.RecordCount;
                MergeMetricDict(bEntry.Acc.Metrics, slot.Acc.Metrics, valSpecs);
            }
        }

        result.TotalDistinctColumnBuckets = rawBucketMap.Count;
        var maxCols = Math.Clamp(request.MaxColumnBuckets, 1, 60);

        var colSortDir = colDims.FirstOrDefault()?.SortDirection?.ToLowerInvariant() ?? "asc";
        var orderedRawBuckets = SortBuckets(rawBucketMap, colSortDir, primaryMeasureKey, primaryMeasureAgg);

        var keptBucketKeys = new HashSet<string>(StringComparer.Ordinal);
        var overflowBucketKeys = new HashSet<string>(StringComparer.Ordinal);

        if (rawBucketMap.Count > maxCols)
        {
            // When truncating, prioritize top buckets by primary measure so major categories are always visible,
            // unless user explicitly sorted metric_asc
            var rankedForKeep = colSortDir == "metric_asc"
                ? orderedRawBuckets
                : SortBuckets(rawBucketMap, "metric_desc", primaryMeasureKey, primaryMeasureAgg);

            var topSet = rankedForKeep.Take(maxCols).Select(b => b.Key).ToHashSet(StringComparer.Ordinal);
            foreach (var b in orderedRawBuckets)
            {
                if (topSet.Contains(b.Key))
                {
                    keptBucketKeys.Add(b.Key);
                    result.ColumnBuckets.Add(new PivotColumnBucketDto
                    {
                        BucketKey = b.Key,
                        Keys = b.Keys,
                        DisplayLabel = string.Join(" / ", b.Keys),
                        IsOtherBucket = false
                    });
                }
                else
                {
                    overflowBucketKeys.Add(b.Key);
                }
            }

            if (request.GroupOverflowColumnsAsOther && overflowBucketKeys.Count > 0)
            {
                result.ColumnBuckets.Add(new PivotColumnBucketDto
                {
                    BucketKey = OtherBucketKey,
                    Keys = new List<string> { OtherBucketLabel },
                    DisplayLabel = $"{OtherBucketLabel} ({overflowBucketKeys.Count.ToString(CultureInfo.InvariantCulture)})",
                    IsOtherBucket = true
                });
                result.Warnings.Add(
                    $"تعداد دسته‌های ستونی ({rawBucketMap.Count}) بیش از سقف نمایش ({maxCols}) بود؛ {overflowBucketKeys.Count} دسته کمتر پرتکرار در ستون «{OtherBucketLabel}» ادغام شدند.");
            }
            else if (overflowBucketKeys.Count > 0)
            {
                result.IsColumnTruncated = true;
                result.Warnings.Add(
                    $"تعداد دسته‌های ستونی به {maxCols} مورد از مجموع {rawBucketMap.Count} مورد محدود شد.");
            }
        }
        else
        {
            foreach (var b in orderedRawBuckets)
            {
                keptBucketKeys.Add(b.Key);
                result.ColumnBuckets.Add(new PivotColumnBucketDto
                {
                    BucketKey = b.Key,
                    Keys = b.Keys,
                    DisplayLabel = string.Join(" / ", b.Keys),
                    IsOtherBucket = false
                });
            }
        }

        // 3. Build Row Hierarchy + Full Row Totals (using ALL buckets, not just kept, for true row totals)
        if (rowDims.Count == 0)
        {
            // Column-only summary row
            var singleRow = new PivotRowNodeDto
            {
                NodeId = "root_all",
                ParentNodeId = null,
                Level = 0,
                DimensionField = "_all",
                DimensionLabel = "مجموع کل",
                Value = "همه رکوردها",
                PathValues = new List<string> { "همه رکوردها" },
                IsSubtotal = false,
                HasChildren = false,
                RecordCount = payload.TotalSourceRowCount
            };

            var totalRowAcc = new CellAccumulator();
            var otherAcc = new CellAccumulator();

            foreach (var slot in mergedCells.Values)
            {
                var bk = string.Join(KeySeparator, slot.ColKeys);
                totalRowAcc.RecordCount += slot.Acc.RecordCount;
                MergeMetricDict(totalRowAcc.Metrics, slot.Acc.Metrics, valSpecs);

                if (keptBucketKeys.Contains(bk))
                {
                    foreach (var m in result.Measures)
                    {
                        singleRow.Cells[$"{bk}::{m.Key}"] = ExtractMeasureValue(slot.Acc.Metrics, m.Key, m.Aggregation);
                    }
                }
                else if (overflowBucketKeys.Contains(bk) && request.GroupOverflowColumnsAsOther)
                {
                    otherAcc.RecordCount += slot.Acc.RecordCount;
                    MergeMetricDict(otherAcc.Metrics, slot.Acc.Metrics, valSpecs);
                }
            }

            if (overflowBucketKeys.Count > 0 && request.GroupOverflowColumnsAsOther)
            {
                foreach (var m in result.Measures)
                {
                    singleRow.Cells[$"{OtherBucketKey}::{m.Key}"] = ExtractMeasureValue(otherAcc.Metrics, m.Key, m.Aggregation);
                }
            }

            foreach (var m in result.Measures)
            {
                var rowTotalVal = payload.GrandTotalRollups.TryGetValue(m.Key, out var exactVal)
                    ? exactVal
                    : ExtractMeasureValue(totalRowAcc.Metrics, m.Key, m.Aggregation);
                singleRow.RowTotals[m.Key] = rowTotalVal;
                result.GrandTotals[m.Key] = rowTotalVal;
            }

            foreach (var bucket in result.ColumnBuckets)
            {
                foreach (var m in result.Measures)
                {
                    var cellKey = $"{bucket.BucketKey}::{m.Key}";
                    if (!bucket.IsOtherBucket && payload.ColumnTotalRollups.TryGetValue(bucket.BucketKey, out var colMap) && colMap.TryGetValue(m.Key, out var exactCol))
                    {
                        result.ColumnTotals[cellKey] = exactCol;
                    }
                    else
                    {
                        singleRow.Cells.TryGetValue(cellKey, out var cVal);
                        result.ColumnTotals[cellKey] = cVal;
                    }
                }
            }

            result.Rows.Add(singleRow);
            result.TotalDistinctRowGroups = 1;
        }
        else
        {
            // Group slots by full row key tuple
            var slotsByRowPath = new Dictionary<string, List<(List<string> RowKeys, List<string> ColKeys, CellAccumulator Acc)>>(StringComparer.Ordinal);
            foreach (var slot in mergedCells.Values)
            {
                var rk = string.Join(KeySeparator, slot.RowKeys);
                if (!slotsByRowPath.TryGetValue(rk, out var list))
                {
                    list = new();
                    slotsByRowPath[rk] = list;
                }
                list.Add(slot);
            }

            // Build recursive tree
            var (rootNodes, rootAccumulators) = BuildRowLevelNodes(
                slotsByRowPath.Values.SelectMany(x => x).ToList(),
                level: 0,
                parentNodeId: null,
                parentPath: new List<string>(),
                rowDims,
                colDims,
                valSpecs,
                result.Measures,
                keptBucketKeys,
                overflowBucketKeys,
                request.GroupOverflowColumnsAsOther,
                payload.RowSubtotalRollups);

            // Compute ColumnTotals & GrandTotals across ALL un-truncated slots first
            var allColAccumulators = new Dictionary<string, CellAccumulator>(StringComparer.Ordinal);
            var otherColAcc = new CellAccumulator();
            var grandAcc = new CellAccumulator();

            foreach (var slot in mergedCells.Values)
            {
                grandAcc.RecordCount += slot.Acc.RecordCount;
                MergeMetricDict(grandAcc.Metrics, slot.Acc.Metrics, valSpecs);

                if (colDims.Count > 0)
                {
                    var bk = string.Join(KeySeparator, slot.ColKeys);
                    if (keptBucketKeys.Contains(bk))
                    {
                        if (!allColAccumulators.TryGetValue(bk, out var cAcc))
                        {
                            cAcc = new CellAccumulator();
                            allColAccumulators[bk] = cAcc;
                        }
                        cAcc.RecordCount += slot.Acc.RecordCount;
                        MergeMetricDict(cAcc.Metrics, slot.Acc.Metrics, valSpecs);
                    }
                    else if (overflowBucketKeys.Contains(bk) && request.GroupOverflowColumnsAsOther)
                    {
                        otherColAcc.RecordCount += slot.Acc.RecordCount;
                        MergeMetricDict(otherColAcc.Metrics, slot.Acc.Metrics, valSpecs);
                    }
                }
            }

            foreach (var bucket in result.ColumnBuckets)
            {
                foreach (var m in result.Measures)
                {
                    var cellKey = $"{bucket.BucketKey}::{m.Key}";
                    if (!bucket.IsOtherBucket && payload.ColumnTotalRollups.TryGetValue(bucket.BucketKey, out var exactColMap) && exactColMap.TryGetValue(m.Key, out var exactVal))
                    {
                        result.ColumnTotals[cellKey] = exactVal;
                    }
                    else if (bucket.IsOtherBucket)
                    {
                        result.ColumnTotals[cellKey] = ExtractMeasureValue(otherColAcc.Metrics, m.Key, m.Aggregation);
                    }
                    else if (allColAccumulators.TryGetValue(bucket.BucketKey, out var cAcc))
                    {
                        result.ColumnTotals[cellKey] = ExtractMeasureValue(cAcc.Metrics, m.Key, m.Aggregation);
                    }
                    else
                    {
                        result.ColumnTotals[cellKey] = null;
                    }
                }
            }

            foreach (var m in result.Measures)
            {
                if (payload.GrandTotalRollups.TryGetValue(m.Key, out var exactGrand))
                {
                    result.GrandTotals[m.Key] = exactGrand;
                }
                else
                {
                    result.GrandTotals[m.Key] = ExtractMeasureValue(grandAcc.Metrics, m.Key, m.Aggregation);
                }
            }

            // Apply post-pivot column sort across every level BEFORE MaxRowGroups truncation
            if (request.SortBy != null)
            {
                var appliedSort = TryApplyPostPivotSort(rootNodes, request.SortBy, result);
                result.ActiveSort = appliedSort;
            }

            result.TotalDistinctRowGroups = rootNodes.Count;
            var maxRows = Math.Clamp(request.MaxRowGroups, 1, 2000);
            if (rootNodes.Count > maxRows)
            {
                result.IsRowTruncated = true;
                result.Warnings.Add(
                    $"تعداد گروه‌های سطری سطح اول به {maxRows} مورد از مجموع {rootNodes.Count} مورد محدود شد. برای مشاهده دقیق‌تر از فیلترها استفاده کنید.");
                rootNodes = rootNodes.Take(maxRows).ToList();
            }

            // Flatten pre-order tree into result.Rows
            FlattenRowTree(rootNodes, result.Rows);
        }

        // 4. Apply ShowAs percentage transformations after raw totals are computed
        ApplyShowAsTransformations(result);

        return result;
    }

    private sealed class TreeNodeWrapper
    {
        public required PivotRowNodeDto Node { get; init; }
        public required List<TreeNodeWrapper> Children { get; init; }
        public required CellAccumulator TotalAcc { get; init; }
    }

    private static (List<TreeNodeWrapper> Nodes, CellAccumulator LevelAcc) BuildRowLevelNodes(
        List<(List<string> RowKeys, List<string> ColKeys, CellAccumulator Acc)> slots,
        int level,
        string? parentNodeId,
        List<string> parentPath,
        List<PivotDimensionSpecDto> rowDims,
        List<PivotDimensionSpecDto> colDims,
        List<PivotValueSpecDto> valSpecs,
        List<PivotMeasureMetaDto> measures,
        HashSet<string> keptBucketKeys,
        HashSet<string> overflowBucketKeys,
        bool groupOther,
        Dictionary<string, Dictionary<string, decimal?>> rowRollups)
    {
        var dimSpec = rowDims[level];
        var isLastLevel = level == rowDims.Count - 1;
        var groupedByDim = slots.GroupBy(s => s.RowKeys[level], StringComparer.Ordinal);

        var levelAcc = new CellAccumulator();
        var wrappers = new List<TreeNodeWrapper>();

        foreach (var grp in groupedByDim)
        {
            var dimVal = grp.Key;
            var currentPath = new List<string>(parentPath) { dimVal };
            var pathKey = string.Join(KeySeparator, currentPath);
            var nodeId = $"{level}::{pathKey}";

            var grpSlots = grp.ToList();
            var nodeCells = new Dictionary<string, decimal?>(StringComparer.Ordinal);
            var nodeTotalAcc = new CellAccumulator();
            var children = new List<TreeNodeWrapper>();

            if (isLastLevel)
            {
                var otherAcc = new CellAccumulator();
                foreach (var s in grpSlots)
                {
                    nodeTotalAcc.RecordCount += s.Acc.RecordCount;
                    MergeMetricDict(nodeTotalAcc.Metrics, s.Acc.Metrics, valSpecs);

                    if (colDims.Count > 0)
                    {
                        var bk = string.Join(KeySeparator, s.ColKeys);
                        if (keptBucketKeys.Contains(bk))
                        {
                            foreach (var m in measures)
                            {
                                nodeCells[$"{bk}::{m.Key}"] = ExtractMeasureValue(s.Acc.Metrics, m.Key, m.Aggregation);
                            }
                        }
                        else if (overflowBucketKeys.Contains(bk) && groupOther)
                        {
                            otherAcc.RecordCount += s.Acc.RecordCount;
                            MergeMetricDict(otherAcc.Metrics, s.Acc.Metrics, valSpecs);
                        }
                    }
                }

                if (colDims.Count > 0 && overflowBucketKeys.Count > 0 && groupOther)
                {
                    foreach (var m in measures)
                    {
                        nodeCells[$"{OtherBucketKey}::{m.Key}"] = ExtractMeasureValue(otherAcc.Metrics, m.Key, m.Aggregation);
                    }
                }
            }
            else
            {
                var childResult = BuildRowLevelNodes(
                    grpSlots,
                    level + 1,
                    nodeId,
                    currentPath,
                    rowDims,
                    colDims,
                    valSpecs,
                    measures,
                    keptBucketKeys,
                    overflowBucketKeys,
                    groupOther,
                    rowRollups);

                children = childResult.Nodes;

                // Roll up cell values across grpSlots for subtotal cells
                var cellBucketAccs = new Dictionary<string, CellAccumulator>(StringComparer.Ordinal);
                var otherAcc = new CellAccumulator();

                foreach (var s in grpSlots)
                {
                    nodeTotalAcc.RecordCount += s.Acc.RecordCount;
                    MergeMetricDict(nodeTotalAcc.Metrics, s.Acc.Metrics, valSpecs);

                    if (colDims.Count > 0)
                    {
                        var bk = string.Join(KeySeparator, s.ColKeys);
                        if (keptBucketKeys.Contains(bk))
                        {
                            if (!cellBucketAccs.TryGetValue(bk, out var ba))
                            {
                                ba = new CellAccumulator();
                                cellBucketAccs[bk] = ba;
                            }
                            ba.RecordCount += s.Acc.RecordCount;
                            MergeMetricDict(ba.Metrics, s.Acc.Metrics, valSpecs);
                        }
                        else if (overflowBucketKeys.Contains(bk) && groupOther)
                        {
                            otherAcc.RecordCount += s.Acc.RecordCount;
                            MergeMetricDict(otherAcc.Metrics, s.Acc.Metrics, valSpecs);
                        }
                    }
                }

                foreach (var (bk, ba) in cellBucketAccs)
                {
                    foreach (var m in measures)
                    {
                        nodeCells[$"{bk}::{m.Key}"] = ExtractMeasureValue(ba.Metrics, m.Key, m.Aggregation);
                    }
                }

                if (colDims.Count > 0 && overflowBucketKeys.Count > 0 && groupOther)
                {
                    foreach (var m in measures)
                    {
                        nodeCells[$"{OtherBucketKey}::{m.Key}"] = ExtractMeasureValue(otherAcc.Metrics, m.Key, m.Aggregation);
                    }
                }
            }

            var rowTotals = new Dictionary<string, decimal?>(StringComparer.Ordinal);
            foreach (var m in measures)
            {
                if (rowRollups.TryGetValue(pathKey, out var exactMap) && exactMap.TryGetValue(m.Key, out var exactVal))
                {
                    rowTotals[m.Key] = exactVal;
                }
                else
                {
                    rowTotals[m.Key] = ExtractMeasureValue(nodeTotalAcc.Metrics, m.Key, m.Aggregation);
                }
            }

            levelAcc.RecordCount += nodeTotalAcc.RecordCount;
            MergeMetricDict(levelAcc.Metrics, nodeTotalAcc.Metrics, valSpecs);

            wrappers.Add(new TreeNodeWrapper
            {
                Node = new PivotRowNodeDto
                {
                    NodeId = nodeId,
                    ParentNodeId = parentNodeId,
                    Level = level,
                    DimensionField = dimSpec.FieldName,
                    DimensionLabel = dimVal,
                    Value = dimVal,
                    PathValues = currentPath,
                    IsSubtotal = !isLastLevel,
                    HasChildren = !isLastLevel && children.Count > 0,
                    RecordCount = nodeTotalAcc.RecordCount,
                    Cells = nodeCells,
                    RowTotals = rowTotals
                },
                Children = children,
                TotalAcc = nodeTotalAcc
            });
        }

        // Sort nodes at this level
        var primaryKey = GetMeasureKey(0);
        var sortDir = dimSpec.SortDirection?.ToLowerInvariant() ?? "asc";
        wrappers = sortDir switch
        {
            "desc" => wrappers.OrderByDescending(w => w.Node.Value, StringComparer.CurrentCultureIgnoreCase).ToList(),
            "metric_desc" => wrappers.OrderByDescending(w => w.Node.RowTotals.GetValueOrDefault(primaryKey) ?? decimal.MinValue).ThenBy(w => w.Node.Value, StringComparer.CurrentCultureIgnoreCase).ToList(),
            "metric_asc" => wrappers.OrderBy(w => w.Node.RowTotals.GetValueOrDefault(primaryKey) ?? decimal.MaxValue).ThenBy(w => w.Node.Value, StringComparer.CurrentCultureIgnoreCase).ToList(),
            _ => wrappers.OrderBy(w => w.Node.Value, StringComparer.CurrentCultureIgnoreCase).ToList()
        };

        return (wrappers, levelAcc);
    }

    private static void FlattenRowTree(List<TreeNodeWrapper> nodes, List<PivotRowNodeDto> target)
    {
        foreach (var w in nodes)
        {
            target.Add(w.Node);
            if (w.Children.Count > 0)
            {
                FlattenRowTree(w.Children, target);
            }
        }
    }

    private static PivotSortSpecDto? TryApplyPostPivotSort(
        List<TreeNodeWrapper> rootNodes,
        PivotSortSpecDto sortBy,
        PivotExecutionResultDto result)
    {
        if (rootNodes.Count == 0) return null;

        var targetType = sortBy.TargetType?.Trim() ?? "RowTotal";
        var isDesc = string.Equals(sortBy.Direction?.Trim(), "desc", StringComparison.OrdinalIgnoreCase);

        if (targetType.Equals("RowDimension", StringComparison.OrdinalIgnoreCase))
        {
            SortWrappersRecursively(rootNodes, w => w.Node.Value, isDesc);
            return new PivotSortSpecDto
            {
                TargetType = "RowDimension",
                Direction = isDesc ? "desc" : "asc"
            };
        }

        if (targetType.Equals("RowTotal", StringComparison.OrdinalIgnoreCase))
        {
            var measure = result.Measures.FirstOrDefault(m =>
                string.Equals(m.Key, sortBy.MeasureKey, StringComparison.OrdinalIgnoreCase));
            if (measure == null) return null;

            SortWrappersRecursively(
                rootNodes,
                w => w.Node.RowTotals.GetValueOrDefault(measure.Key),
                isDesc);

            return new PivotSortSpecDto
            {
                TargetType = "RowTotal",
                MeasureKey = measure.Key,
                Direction = isDesc ? "desc" : "asc"
            };
        }

        if (targetType.Equals("Cell", StringComparison.OrdinalIgnoreCase))
        {
            var bucket = result.ColumnBuckets.FirstOrDefault(b =>
                string.Equals(b.BucketKey, sortBy.BucketKey, StringComparison.Ordinal));
            var measure = result.Measures.FirstOrDefault(m =>
                string.Equals(m.Key, sortBy.MeasureKey, StringComparison.OrdinalIgnoreCase));
            if (bucket == null || measure == null) return null;

            var cellKey = $"{bucket.BucketKey}::{measure.Key}";
            var isRowShare = measure.ShowAs.Equals("PercentOfRowTotal", StringComparison.OrdinalIgnoreCase);

            SortWrappersRecursively(
                rootNodes,
                w =>
                {
                    if (!w.Node.Cells.TryGetValue(cellKey, out var cellVal) || !cellVal.HasValue)
                        return null;
                    if (!isRowShare)
                        return cellVal.Value;
                    var rt = w.Node.RowTotals.GetValueOrDefault(measure.Key) ?? 0m;
                    return rt != 0m ? (cellVal.Value / rt) * 100m : 0m;
                },
                isDesc);

            return new PivotSortSpecDto
            {
                TargetType = "Cell",
                BucketKey = bucket.BucketKey,
                MeasureKey = measure.Key,
                Direction = isDesc ? "desc" : "asc"
            };
        }

        return null;
    }

    private static void SortWrappersRecursively(
        List<TreeNodeWrapper> nodes,
        Func<TreeNodeWrapper, string> labelSelector,
        bool isDesc)
    {
        foreach (var w in nodes)
        {
            if (w.Children.Count > 0)
                SortWrappersRecursively(w.Children, labelSelector, isDesc);
        }

        var sorted = isDesc
            ? nodes.OrderByDescending(labelSelector, StringComparer.CurrentCultureIgnoreCase).ToList()
            : nodes.OrderBy(labelSelector, StringComparer.CurrentCultureIgnoreCase).ToList();

        nodes.Clear();
        nodes.AddRange(sorted);
    }

    private static void SortWrappersRecursively(
        List<TreeNodeWrapper> nodes,
        Func<TreeNodeWrapper, decimal?> valueSelector,
        bool isDesc)
    {
        foreach (var w in nodes)
        {
            if (w.Children.Count > 0)
                SortWrappersRecursively(w.Children, valueSelector, isDesc);
        }

        // Nulls always sort last in both ASC and DESC directions
        var sorted = isDesc
            ? nodes.OrderBy(w => valueSelector(w).HasValue ? 0 : 1)
                   .ThenByDescending(w => valueSelector(w) ?? decimal.MinValue)
                   .ThenBy(w => w.Node.Value, StringComparer.CurrentCultureIgnoreCase)
                   .ToList()
            : nodes.OrderBy(w => valueSelector(w).HasValue ? 0 : 1)
                   .ThenBy(w => valueSelector(w) ?? decimal.MaxValue)
                   .ThenBy(w => w.Node.Value, StringComparer.CurrentCultureIgnoreCase)
                   .ToList();

        nodes.Clear();
        nodes.AddRange(sorted);
    }

    private static void ApplyShowAsTransformations(PivotExecutionResultDto result)
    {
        var percentMeasures = result.Measures
            .Where(m => !string.IsNullOrWhiteSpace(m.ShowAs) && !m.ShowAs.Equals("Value", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (percentMeasures.Count == 0)
            return;

        foreach (var m in percentMeasures)
        {
            var mode = m.ShowAs.ToLowerInvariant();
            var grandTotal = result.GrandTotals.GetValueOrDefault(m.Key) ?? 0m;

            foreach (var row in result.Rows)
            {
                var rowTotal = row.RowTotals.GetValueOrDefault(m.Key) ?? 0m;

                foreach (var bucket in result.ColumnBuckets)
                {
                    var cellKey = $"{bucket.BucketKey}::{m.Key}";
                    if (!row.Cells.TryGetValue(cellKey, out var rawCell) || !rawCell.HasValue)
                        continue;

                    decimal denom = mode switch
                    {
                        "percentofrowtotal" => rowTotal,
                        "percentofcolumntotal" => result.ColumnTotals.GetValueOrDefault(cellKey) ?? 0m,
                        _ => grandTotal
                    };

                    row.Cells[cellKey] = denom != 0m
                        ? Math.Round((rawCell.Value / denom) * 100m, 2)
                        : 0m;
                }

                if (mode == "percentofrowtotal")
                {
                    row.RowTotals[m.Key] = rowTotal != 0m ? 100m : 0m;
                }
                else
                {
                    row.RowTotals[m.Key] = grandTotal != 0m ? Math.Round((rowTotal / grandTotal) * 100m, 2) : 0m;
                }
            }

            foreach (var bucket in result.ColumnBuckets)
            {
                var cellKey = $"{bucket.BucketKey}::{m.Key}";
                if (!result.ColumnTotals.TryGetValue(cellKey, out var colTotal) || !colTotal.HasValue)
                    continue;

                if (mode == "percentofcolumntotal")
                {
                    result.ColumnTotals[cellKey] = colTotal.Value != 0m ? 100m : 0m;
                }
                else
                {
                    result.ColumnTotals[cellKey] = grandTotal != 0m ? Math.Round((colTotal.Value / grandTotal) * 100m, 2) : 0m;
                }
            }

            result.GrandTotals[m.Key] = grandTotal != 0m ? 100m : 0m;
        }
    }

    private static List<(string Key, List<string> Keys, CellAccumulator Acc)> SortBuckets(
        Dictionary<string, (List<string> Keys, CellAccumulator Acc)> rawBucketMap,
        string sortDir,
        string primaryMeasureKey,
        string primaryAgg)
    {
        var items = rawBucketMap.Select(kvp => (kvp.Key, kvp.Value.Keys, kvp.Value.Acc));
        return sortDir switch
        {
            "desc" => items.OrderByDescending(b => b.Key, StringComparer.CurrentCultureIgnoreCase).ToList(),
            "metric_desc" => items.OrderByDescending(b => ExtractMeasureValue(b.Acc.Metrics, primaryMeasureKey, primaryAgg) ?? decimal.MinValue)
                                  .ThenBy(b => b.Key, StringComparer.CurrentCultureIgnoreCase).ToList(),
            "metric_asc" => items.OrderBy(b => ExtractMeasureValue(b.Acc.Metrics, primaryMeasureKey, primaryAgg) ?? decimal.MaxValue)
                                 .ThenBy(b => b.Key, StringComparer.CurrentCultureIgnoreCase).ToList(),
            _ => items.OrderBy(b => b.Key, StringComparer.CurrentCultureIgnoreCase).ToList()
        };
    }

    private static Dictionary<string, RawMeasureState> CreateMeasureStateDict(List<PivotValueSpecDto> valSpecs)
    {
        var dict = new Dictionary<string, RawMeasureState>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < valSpecs.Count; i++)
        {
            var isDistinct = valSpecs[i].Aggregation.Equals("CountDistinct", StringComparison.OrdinalIgnoreCase);
            dict[GetMeasureKey(i)] = new RawMeasureState
            {
                DistinctValues = isDistinct ? new HashSet<string>(StringComparer.OrdinalIgnoreCase) : null
            };
        }
        return dict;
    }

    private static void AccumulateRowMeasures(
        Dictionary<string, RawMeasureState> states,
        Dictionary<string, object?> row,
        List<PivotValueSpecDto> valSpecs)
    {
        for (int i = 0; i < valSpecs.Count; i++)
        {
            var spec = valSpecs[i];
            var mKey = GetMeasureKey(i);
            var st = states[mKey];

            if (spec.FieldName.Equals(RowCountFieldName, StringComparison.OrdinalIgnoreCase))
            {
                st.Count++;
                st.Sum += 1m;
                st.SumForAvg += 1m;
                st.CountForAvg++;
                st.Min = st.Min.HasValue ? Math.Min(st.Min.Value, 1m) : 1m;
                st.Max = st.Max.HasValue ? Math.Max(st.Max.Value, 1m) : 1m;
                continue;
            }

            row.TryGetValue(spec.FieldName, out var rawVal);
            if (rawVal == null || rawVal == DBNull.Value)
                continue;

            var strVal = rawVal.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(strVal) || strVal == "-")
                continue;

            st.Count++;

            if (st.DistinctValues != null)
            {
                st.DistinctValues.Add(strVal);
            }

            if (TryConvertToDecimal(rawVal, out var decVal))
            {
                st.Sum += decVal;
                st.SumForAvg += decVal;
                st.CountForAvg++;
                st.Min = st.Min.HasValue ? Math.Min(st.Min.Value, decVal) : decVal;
                st.Max = st.Max.HasValue ? Math.Max(st.Max.Value, decVal) : decVal;
            }
        }
    }

    private static Dictionary<string, PivotMetricAggregateDto> FinalizeMeasureStates(
        Dictionary<string, RawMeasureState> states,
        List<PivotValueSpecDto> valSpecs)
    {
        var output = new Dictionary<string, PivotMetricAggregateDto>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < valSpecs.Count; i++)
        {
            var mKey = GetMeasureKey(i);
            var agg = valSpecs[i].Aggregation.ToLowerInvariant();
            var st = states[mKey];

            decimal? val = agg switch
            {
                "count" => st.Count,
                "countdistinct" => st.DistinctValues?.Count ?? 0,
                "sum" => st.Sum,
                "average" => st.CountForAvg > 0 ? Math.Round(st.SumForAvg / st.CountForAvg, 2) : null,
                "min" => st.Min,
                "max" => st.Max,
                _ => st.Count
            };

            output[mKey] = new PivotMetricAggregateDto
            {
                Value = val,
                SumForAvg = st.SumForAvg,
                CountForAvg = st.CountForAvg
            };
        }
        return output;
    }

    private static Dictionary<string, decimal?> FinalizeMeasureValuesOnly(
        Dictionary<string, RawMeasureState> states,
        List<PivotValueSpecDto> valSpecs)
    {
        var output = new Dictionary<string, decimal?>(StringComparer.OrdinalIgnoreCase);
        var fin = FinalizeMeasureStates(states, valSpecs);
        foreach (var (k, v) in fin)
            output[k] = v.Value;
        return output;
    }

    private static void MergeMetricDict(
        Dictionary<string, PivotMetricAggregateDto> target,
        Dictionary<string, PivotMetricAggregateDto> source,
        List<PivotValueSpecDto> valSpecs)
    {
        for (int i = 0; i < valSpecs.Count; i++)
        {
            var mKey = GetMeasureKey(i);
            if (!source.TryGetValue(mKey, out var srcAgg))
                continue;

            if (!target.TryGetValue(mKey, out var tgtAgg))
            {
                target[mKey] = new PivotMetricAggregateDto
                {
                    Value = srcAgg.Value,
                    SumForAvg = srcAgg.SumForAvg,
                    CountForAvg = srcAgg.CountForAvg
                };
                continue;
            }

            var agg = valSpecs[i].Aggregation.ToLowerInvariant();
            switch (agg)
            {
                case "count":
                case "countdistinct":
                case "sum":
                    tgtAgg.Value = (tgtAgg.Value ?? 0m) + (srcAgg.Value ?? 0m);
                    break;
                case "average":
                    tgtAgg.SumForAvg += srcAgg.SumForAvg;
                    tgtAgg.CountForAvg += srcAgg.CountForAvg;
                    tgtAgg.Value = tgtAgg.CountForAvg > 0
                        ? Math.Round(tgtAgg.SumForAvg / tgtAgg.CountForAvg, 2)
                        : null;
                    break;
                case "min":
                    if (srcAgg.Value.HasValue)
                        tgtAgg.Value = tgtAgg.Value.HasValue ? Math.Min(tgtAgg.Value.Value, srcAgg.Value.Value) : srcAgg.Value.Value;
                    break;
                case "max":
                    if (srcAgg.Value.HasValue)
                        tgtAgg.Value = tgtAgg.Value.HasValue ? Math.Max(tgtAgg.Value.Value, srcAgg.Value.Value) : srcAgg.Value.Value;
                    break;
            }
        }
    }

    private static decimal? ExtractMeasureValue(
        Dictionary<string, PivotMetricAggregateDto> metrics,
        string mKey,
        string aggregation)
    {
        if (!metrics.TryGetValue(mKey, out var agg))
            return null;

        if (aggregation.Equals("Average", StringComparison.OrdinalIgnoreCase))
            return agg.CountForAvg > 0 ? Math.Round(agg.SumForAvg / agg.CountForAvg, 2) : null;

        return agg.Value;
    }

    private static bool TryConvertToDecimal(object rawVal, out decimal decVal)
    {
        if (rawVal is decimal d) { decVal = d; return true; }
        if (rawVal is double dbl && !double.IsNaN(dbl) && !double.IsInfinity(dbl)) { decVal = (decimal)dbl; return true; }
        if (rawVal is float flt && !float.IsNaN(flt) && !float.IsInfinity(flt)) { decVal = (decimal)flt; return true; }
        if (rawVal is long l) { decVal = l; return true; }
        if (rawVal is int i) { decVal = i; return true; }
        if (rawVal is short s) { decVal = s; return true; }
        if (rawVal is byte b) { decVal = b; return true; }

        var clean = Regex.Replace(CustomDatasetFieldHelper.ToEnglishDigits(rawVal.ToString() ?? string.Empty), @"[,،٬\s]", "");
        return decimal.TryParse(clean, NumberStyles.Any, CultureInfo.InvariantCulture, out decVal);
    }
}
