using System;
using System.Collections.Generic;

namespace TaxSummary.Application.DTOs.Reporting;

public class PivotDimensionSpecDto
{
    public string FieldName { get; set; } = string.Empty;
    public string? DateGranularity { get; set; } // null | "exact" | "year" | "yearMonth"
    public string SortDirection { get; set; } = "asc"; // "asc" | "desc" | "metric_desc" | "metric_asc"
}

public class PivotValueSpecDto
{
    public string FieldName { get; set; } = "_row_count";
    public string Aggregation { get; set; } = "Count"; // "Count" | "CountDistinct" | "Sum" | "Average" | "Min" | "Max"
    public string? CustomLabel { get; set; }
    public string ShowAs { get; set; } = "Value"; // "Value" | "PercentOfGrandTotal" | "PercentOfRowTotal" | "PercentOfColumnTotal"
}

public class PivotFilterConditionDto
{
    public string FieldName { get; set; } = string.Empty;
    public List<string> SelectedValues { get; set; } = new();
    public bool IncludeNullOrEmpty { get; set; } = true;
    public string? DateGranularity { get; set; } // null | "exact" | "year" | "yearMonth"
}

public class PivotSortSpecDto
{
    public string TargetType { get; set; } = "RowTotal"; // "RowDimension" | "RowTotal" | "Cell"
    public string? BucketKey { get; set; }
    public string? MeasureKey { get; set; }
    public string Direction { get; set; } = "desc"; // "asc" | "desc"
}

public class PivotQueryRequestDto
{
    public ReportFilterParametersDto FilterParameters { get; set; } = new();
    public List<PivotDimensionSpecDto> RowFields { get; set; } = new();
    public List<PivotDimensionSpecDto> ColumnFields { get; set; } = new();
    public List<PivotValueSpecDto> ValueFields { get; set; } = new();
    public List<PivotFilterConditionDto> PivotFilters { get; set; } = new();
    public PivotSortSpecDto? SortBy { get; set; }
    public int MaxRowGroups { get; set; } = 500;
    public int MaxColumnBuckets { get; set; } = 30;
    public bool GroupOverflowColumnsAsOther { get; set; } = true;
    public bool IncludeRawDataSheetInExport { get; set; } = false;
}

public class PivotFieldValuesRequestDto
{
    public string FieldName { get; set; } = string.Empty;
    public ReportFilterParametersDto? FilterParameters { get; set; }
    public string? SearchTerm { get; set; }
    public int Limit { get; set; } = 200;
}

public class PivotDimensionMetaDto
{
    public string FieldName { get; set; } = string.Empty;
    public string PersianLabel { get; set; } = string.Empty;
    public string DataType { get; set; } = "string";
    public string? DateGranularity { get; set; }
}

public class PivotMeasureMetaDto
{
    public string Key { get; set; } = string.Empty;
    public string FieldName { get; set; } = string.Empty;
    public string PersianLabel { get; set; } = string.Empty;
    public string Aggregation { get; set; } = "Count";
    public string DataType { get; set; } = "number";
    public string ShowAs { get; set; } = "Value";
}

public class PivotColumnBucketDto
{
    public string BucketKey { get; set; } = string.Empty;
    public List<string> Keys { get; set; } = new();
    public string DisplayLabel { get; set; } = string.Empty;
    public bool IsOtherBucket { get; set; }
}

public class PivotRowNodeDto
{
    public string NodeId { get; set; } = string.Empty;
    public string? ParentNodeId { get; set; }
    public int Level { get; set; }
    public string DimensionField { get; set; } = string.Empty;
    public string DimensionLabel { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public List<string> PathValues { get; set; } = new();
    public bool IsSubtotal { get; set; }
    public bool HasChildren { get; set; }
    public long RecordCount { get; set; }
    public Dictionary<string, decimal?> Cells { get; set; } = new();
    public Dictionary<string, decimal?> RowTotals { get; set; } = new();
}

public class PivotExecutionResultDto
{
    public string ReportCode { get; set; } = string.Empty;
    public string ReportTitle { get; set; } = string.Empty;
    public string SourceKind { get; set; } = "System";
    public DateTime ExecutedAt { get; set; }
    public long QueryDurationMs { get; set; }
    public long TotalSourceRowCount { get; set; }
    public List<PivotDimensionMetaDto> RowDimensions { get; set; } = new();
    public List<PivotDimensionMetaDto> ColumnDimensions { get; set; } = new();
    public List<PivotMeasureMetaDto> Measures { get; set; } = new();
    public List<PivotColumnBucketDto> ColumnBuckets { get; set; } = new();
    public List<PivotRowNodeDto> Rows { get; set; } = new();
    public Dictionary<string, decimal?> ColumnTotals { get; set; } = new();
    public Dictionary<string, decimal?> GrandTotals { get; set; } = new();
    public bool IsRowTruncated { get; set; }
    public bool IsColumnTruncated { get; set; }
    public int TotalDistinctRowGroups { get; set; }
    public int TotalDistinctColumnBuckets { get; set; }
    public PivotSortSpecDto? ActiveSort { get; set; }
    public List<string> Warnings { get; set; } = new();
}

/// <summary>
/// Intermediate grouped rows payload produced by SQL Server / SQLite / System query engines
/// prior to hierarchical cross-tab assembly in PivotMatrixBuilder.
/// </summary>
public class PivotMetricAggregateDto
{
    public decimal? Value { get; set; }
    public decimal SumForAvg { get; set; }
    public long CountForAvg { get; set; }
}

public class PivotGroupedRowInputDto
{
    public List<string> RowKeys { get; set; } = new();
    public List<string> ColumnKeys { get; set; } = new();
    public long RecordCount { get; set; }
    public Dictionary<string, PivotMetricAggregateDto> Values { get; set; } = new();
}

public class PivotGroupedDataPayloadDto
{
    public long TotalSourceRowCount { get; set; }
    public List<PivotGroupedRowInputDto> DetailRows { get; set; } = new();
    public Dictionary<string, Dictionary<string, decimal?>> RowSubtotalRollups { get; set; } = new();
    public Dictionary<string, Dictionary<string, decimal?>> ColumnTotalRollups { get; set; } = new();
    public Dictionary<string, decimal?> GrandTotalRollups { get; set; } = new();
}
