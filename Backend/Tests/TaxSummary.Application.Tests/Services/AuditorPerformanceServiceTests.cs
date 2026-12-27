using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Infrastructure.Services.Reporting;
using Xunit;

namespace TaxSummary.Application.Tests.Services;

public class AuditorPerformanceServiceTests
{
    [Fact]
    public void SemanticAuditFieldMapper_WithStandard1405Columns_MapsAllKeyFieldsCorrectly()
    {
        // Arrange
        var columns = new List<CustomDatasetColumnDto>
        {
            new() { FieldName = "c_12", OriginalHeader = "نام اداره سنیم" },
            new() { FieldName = "c_32", OriginalHeader = "وضعیت فعلی" },
            new() { FieldName = "c_122", OriginalHeader = "مالیات ابرازی" },
            new() { FieldName = "c_142", OriginalHeader = "تاریخ تخصیص به حسابرس" },
            new() { FieldName = "c_162", OriginalHeader = "کد ملی حسابرس" },
            new() { FieldName = "c_172", OriginalHeader = "نام حسابرس" },
            new() { FieldName = "c_202", OriginalHeader = "مالیات تشخیصی" },
            new() { FieldName = "c_212", OriginalHeader = "تاریخ ابلاغ برگ تشخیص" },
            new() { FieldName = "c_482", OriginalHeader = "مالیات قطعی" },
            new() { FieldName = "c_532", OriginalHeader = "ریسک اظهارنامه" },
        };

        // Act
        var mapper = SemanticAuditFieldMapper.FromColumns(columns);

        // Assert
        Assert.True(mapper.HasAuditorData);
        Assert.Equal("c_172", mapper.AuditorNameField);
        Assert.Equal("c_162", mapper.AuditorNationalIdField);
        Assert.Equal("c_12", mapper.OfficeNameField);
        Assert.Equal("c_122", mapper.DeclaredTaxField);
        Assert.Equal("c_202", mapper.AssessedTaxField);
        Assert.Equal("c_482", mapper.FinalTaxField);
        Assert.Equal("c_142", mapper.AssignmentDateField);
        Assert.Equal("c_212", mapper.NoticeDateField);
        Assert.Equal("c_532", mapper.RiskLevelField);
        Assert.Equal("c_32", mapper.AuditStatusField);
    }

    [Fact]
    public void SemanticAuditFieldMapper_WithAlternateArabicCharacters_NormalizesAndMaps()
    {
        // Arrange with Arabic Yeh and Keheh: "نام حسابرس", "ماليات تشخيصي", "ريسك"
        var columns = new List<CustomDatasetColumnDto>
        {
            new() { FieldName = "col_auditor", OriginalHeader = "نام ممیز رسیدگی‌کننده" },
            new() { FieldName = "col_tax", OriginalHeader = "ماليات تشخيصي" },
            new() { FieldName = "col_risk", OriginalHeader = "سطح ريسك" },
        };

        // Act
        var mapper = SemanticAuditFieldMapper.FromColumns(columns);

        // Assert
        Assert.True(mapper.HasAuditorData);
        Assert.Equal("col_auditor", mapper.AuditorNameField);
        Assert.Equal("col_tax", mapper.AssessedTaxField);
        Assert.Equal("col_risk", mapper.RiskLevelField);
    }

    [Fact]
    public void SemanticAuditFieldMapper_WithoutAuditorColumn_ReturnsHasAuditorDataFalse()
    {
        // Arrange
        var columns = new List<CustomDatasetColumnDto>
        {
            new() { FieldName = "col_1", OriginalHeader = "کد پرونده" },
            new() { FieldName = "col_2", OriginalHeader = "مبلغ مالیات" },
            new() { FieldName = "col_3", OriginalHeader = "نام شرکت" },
        };

        // Act
        var mapper = SemanticAuditFieldMapper.FromColumns(columns);

        // Assert
        Assert.False(mapper.HasAuditorData);
        Assert.Null(mapper.AuditorNameField);
    }

    [Fact]
    public void AuditorScorecardDto_FinalityRate_CalculatesAccuratePercentage()
    {
        // Arrange
        var scorecard = new AuditorScorecardDto
        {
            TotalAssignedCases = 100,
            FinalizedCasesCount = 68
        };

        // Act & Assert
        Assert.Equal(68.0m, scorecard.FinalityRate);
    }

    [Fact]
    public void AuditorScorecardDto_FinalityRate_WithZeroCases_ReturnsZero()
    {
        var scorecard = new AuditorScorecardDto
        {
            TotalAssignedCases = 0,
            FinalizedCasesCount = 0
        };

        Assert.Equal(0m, scorecard.FinalityRate);
    }

    [Fact]
    public void SemanticAuditFieldMapper_WithRep2DecreeColumns_MapsAllDecreeFieldsCorrectly()
    {
        // Arrange with REP_2 decree columns (قرار_2.xlsx)
        var columns = new List<CustomDatasetColumnDto>
        {
            new() { FieldName = "c_52", OriginalHeader = "عنوان مرحله اعتراض" },
            new() { FieldName = "c_72", OriginalHeader = "عنوان مرحله درخواست" },
            new() { FieldName = "c_362", OriginalHeader = "درامد(مأخذ) مشمول مالیات" },
            new() { FieldName = "c_532", OriginalHeader = "مجموع مبلغ اصل مالیات" },
            new() { FieldName = "c_542", OriginalHeader = "مجموع مبلغ عوارض" },
            new() { FieldName = "c_772", OriginalHeader = "کدملی سرپرست مجری قرار" },
            new() { FieldName = "c_782", OriginalHeader = "نام سرپرست مجری قرار" },
            new() { FieldName = "c_812", OriginalHeader = "نام اداره امور سنیم" },
            new() { FieldName = "c_852", OriginalHeader = "تاریخ تخصیص قرار" },
            new() { FieldName = "c_862", OriginalHeader = "تاریخ ثبت گزارش قرار" },
            new() { FieldName = "c_872", OriginalHeader = "تاریخ تایید گزارش قرار" },
        };

        // Act
        var mapper = SemanticAuditFieldMapper.FromColumns(columns);

        // Assert
        Assert.True(mapper.HasAuditorData);
        Assert.True(mapper.IsDecreeReport);
        Assert.Equal("c_782", mapper.AuditorNameField);
        Assert.Equal("c_772", mapper.AuditorNationalIdField);
        Assert.Equal("c_812", mapper.OfficeNameField);
        Assert.Equal("c_362", mapper.DeclaredTaxField);
        Assert.Equal("c_532", mapper.AssessedTaxField);
        Assert.Equal("c_852", mapper.AssignmentDateField);
        Assert.Equal("c_862", mapper.NoticeDateField);
        Assert.Equal("c_52", mapper.RiskLevelField);
        Assert.Equal("c_72", mapper.AuditStatusField);
    }

    [Fact]
    public void AuditorEvaluationRuleSet_DefaultValues_HaveBothModelsEnabledAndSrsAsDefault()
    {
        // Act
        var ruleSet = TaxSummary.Domain.Entities.Reporting.AuditorEvaluationRuleSet.CreateDefault();

        // Assert
        Assert.True(ruleSet.EnableSrsModel);
        Assert.True(ruleSet.EnableLegacySanimModel);
        Assert.Equal("srs", ruleSet.DefaultEvaluationModel);
    }

    [Fact]
    public void AuditorEvaluationRuleSet_Update_UpdatesModelVisibilityAndDefaultModel()
    {
        // Arrange
        var ruleSet = TaxSummary.Domain.Entities.Reporting.AuditorEvaluationRuleSet.CreateDefault();

        // Act - Disable SRS and set legacy as default
        ruleSet.Update(
            title: "قواعد ارزیابی",
            description: "توضیحات",
            weightsMatrixJson: ruleSet.WeightsMatrixJson,
            growthThresholdLegalEntity: 700m,
            growthThresholdIndividual: 500m,
            adjustmentThreshold: 15m,
            dailyDelayPenalty: 0.25m,
            allowedDaysJson: ruleSet.AllowedDaysJson,
            top300TaxpayersCount: 300,
            allowNegativeSpeedScore: false,
            isActive: true,
            enableSrsModel: false,
            enableLegacySanimModel: true,
            defaultEvaluationModel: "LEGACY"
        );

        // Assert
        Assert.False(ruleSet.EnableSrsModel);
        Assert.True(ruleSet.EnableLegacySanimModel);
        Assert.Equal("legacy", ruleSet.DefaultEvaluationModel);

        // Act - Reset
        ruleSet.ResetToDefaults();
        Assert.True(ruleSet.EnableSrsModel);
        Assert.True(ruleSet.EnableLegacySanimModel);
        Assert.Equal("srs", ruleSet.DefaultEvaluationModel);
    }

    [Fact]
    public void FromColumns_DetectsOfficeColumns_IncludingFinalAndInitialOfficeHeaders()
    {
        var cols = new List<CustomDatasetColumnDto>
        {
            new() { FieldName = "c_01", OriginalHeader = "اداره نهایی", PersianLabel = "اداره نهایی" },
            new() { FieldName = "c_02", OriginalHeader = "شناسه حسابرسی", PersianLabel = "شناسه حسابرسی" }
        };

        var mapper = SemanticAuditFieldMapper.FromColumns(cols);

        Assert.False(mapper.HasAuditorData);
        Assert.True(mapper.HasOfficeData);
        Assert.Equal("c_01", mapper.OfficeNameField);
    }

    [Fact]
    public void SanitizeSrsMetricsConfig_ReturnsNullWhenDisabled()
    {
        var result = ExecutiveReportingService.SanitizeSrsMetricsConfig(new ReportSrsMetricsConfigDto
        {
            Enabled = false,
            EnabledIndicators = new() { "AssessmentsIssued" }
        });

        Assert.Null(result);
    }

    [Fact]
    public void SanitizeSrsMetricsConfig_StripsInvalidKeysAndClampsValues()
    {
        var result = ExecutiveReportingService.SanitizeSrsMetricsConfig(new ReportSrsMetricsConfigDto
        {
            Enabled = true,
            EnabledIndicators = new() { "assessmentsissued", "InvalidIndicator", "TaxAdjustment" },
            EnabledCategories = new() { "CorporateOther", "FakeCategory" },
            CustomWeightsMatrix = new()
            {
                ["AssessmentsIssued"] = new()
                {
                    ["CorporateOther"] = 1500m,
                    ["FakeCategory"] = 5m
                },
                ["UnknownIndicator"] = new()
                {
                    ["CorporateOther"] = 2m
                }
            },
            AdjustmentThreshold = 150m,
            DailyDelayPenalty = -2m
        });

        Assert.NotNull(result);
        Assert.True(result!.Enabled);
        Assert.Equal(new[] { "AssessmentsIssued", "TaxAdjustment" }, result.EnabledIndicators);
        Assert.Equal(new[] { "CorporateOther" }, result.EnabledCategories);
        Assert.NotNull(result.CustomWeightsMatrix);
        Assert.Single(result.CustomWeightsMatrix!);
        Assert.Equal(1000m, result.CustomWeightsMatrix!["AssessmentsIssued"]["CorporateOther"]);
        Assert.Equal(100m, result.AdjustmentThreshold);
        Assert.Equal(0m, result.DailyDelayPenalty);
    }

    [Fact]
    public void ApplyReportSrsOverrides_OverridesWeightsAndThresholdsWithoutMutatingGlobal()
    {
        var globalRules = new SrsRuleSetConfigDto
        {
            GrowthThresholdLegalEntity = 700m,
            GrowthThresholdIndividual = 500m,
            AdjustmentThreshold = 15m,
            DailyDelayPenalty = 0.25m,
            WeightsMatrix = new()
            {
                ["AssessmentsIssued"] = new()
                {
                    ["Corporate300"] = 10m,
                    ["CorporateOther"] = 4m
                }
            }
        };

        var reportConfig = new ReportSrsMetricsConfigDto
        {
            Enabled = true,
            CustomWeightsMatrix = new()
            {
                ["AssessmentsIssued"] = new()
                {
                    ["CorporateOther"] = 9.5m
                }
            },
            GrowthThresholdLegalEntity = 600m
        };

        var effective = AuditorPerformanceService.ApplyReportSrsOverrides(globalRules, reportConfig);

        Assert.Equal(9.5m, effective.WeightsMatrix["AssessmentsIssued"]["CorporateOther"]);
        Assert.Equal(10m, effective.WeightsMatrix["AssessmentsIssued"]["Corporate300"]);
        Assert.Equal(600m, effective.GrowthThresholdLegalEntity);
        Assert.Equal(500m, effective.GrowthThresholdIndividual);

        // Ensure global rules were NOT mutated
        Assert.Equal(4m, globalRules.WeightsMatrix["AssessmentsIssued"]["CorporateOther"]);
        Assert.Equal(700m, globalRules.GrowthThresholdLegalEntity);
    }

    private static SrsRuleSetConfigDto BuildDefaultSrsRules(bool allowNegativeSpeedScore = false)
    {
        var ruleSet = TaxSummary.Domain.Entities.Reporting.AuditorEvaluationRuleSet.CreateDefault();
        var dto = AuditorPerformanceService.MapRuleSetToDto(ruleSet);
        dto.AllowNegativeSpeedScore = allowNegativeSpeedScore;
        return dto;
    }

    [Fact]
    public void EvaluateSingleCaseSrs_NonFinalizedCaseWithZeroDaySentinels_DoesNotScoreFinalizedIndicators()
    {
        // Mimics real Sanim un-finalized row (literal 0 in DaysNoticeToFinal / DaysAssignmentToFinal)
        var item = new AuditorCaseRecord
        {
            AuditorName = "تست",
            TaxpayerTin = "14006676789",
            CaseType = "حقوقی",
            TaxSource = "مالیات بر درآمد شرکت ها",
            CurrentStatus = "اعتراض در هیات بدوی",
            AuditStatus = "رسیدگی شده",
            AuditorAssignmentDateJalali = "1404-08-01",
            AssessmentNoticeDateJalali = "1404-11-08",
            FinalNoticeDateJalali = null,
            DeclaredTaxAmount = 100m,
            AssessedTaxAmount = 5000m,
            FinalTaxAmount = 0m,
            DaysAssignmentToNotice = 97,
            DaysAssignmentToFinal = 0,
            DaysNoticeToFinal = 0,
            ImportanceType = "300Parvande"
        };

        var rules = BuildDefaultSrsRules(allowNegativeSpeedScore: false);
        var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "300Parvande", "100Parvande" };
        var top300 = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "14006676789" };

        AuditorPerformanceService.SanitizeZeroDaySentinels(item);
        var breakdown = AuditorPerformanceService.EvaluateSingleCaseSrs(item, rules, top300, tags);

        Assert.Equal("Corporate300", breakdown.CategoryCode);
        Assert.Contains(breakdown.Indicators, i => i.IndicatorCode == "AssessmentsIssued" && i.Points == 10m);
        Assert.DoesNotContain(breakdown.Indicators, i => i.IndicatorCode == "FinalizedAssessments");
        Assert.DoesNotContain(breakdown.Indicators, i => i.IndicatorCode == "TaxpayerAcceptance");
        Assert.DoesNotContain(breakdown.Indicators, i => i.IndicatorCode == "Article238Agreements");
        Assert.DoesNotContain(breakdown.Indicators, i => i.IndicatorCode == "AssessmentGrowth");
        Assert.DoesNotContain(breakdown.Indicators, i => i.IndicatorCode == "TaxAdjustment");
        Assert.DoesNotContain(breakdown.Indicators, i => i.IndicatorCode == "FinalizationSpeed");

        // FR-07: gross +10, delay 37 days * 0.25 = 9.25 (deducted ONCE -> net +0.75)
        var fr07 = Assert.Single(breakdown.Indicators, i => i.IndicatorCode == "IssuanceSpeed");
        Assert.Equal(10m, fr07.Points);
        Assert.Equal(9.25m, fr07.DeductionPoints);
        Assert.Equal(20m, breakdown.PositivePoints);
        Assert.Equal(9.25m, breakdown.DeductionPoints);
        Assert.Equal(10.75m, breakdown.NetPoints);
    }

    [Fact]
    public void EvaluateSingleCaseSrs_UnauditedCaseWithZeroAssignmentToNotice_ScoresZero()
    {
        var item = new AuditorCaseRecord
        {
            AuditorName = "تست",
            TaxpayerTin = "14006676789",
            CaseType = "حقوقی",
            TaxSource = "مالیات بر درآمد شرکت ها",
            CurrentStatus = "اظهارنامه رسیدگی نشده",
            AuditStatus = "رسیدگی نشده",
            AuditorAssignmentDateJalali = "1404-08-01",
            AssessmentNoticeDateJalali = null,
            DaysAssignmentToNotice = 0,
            DaysAssignmentToFinal = 0,
            DaysNoticeToFinal = 0
        };

        AuditorPerformanceService.SanitizeZeroDaySentinels(item);
        var breakdown = AuditorPerformanceService.EvaluateSingleCaseSrs(
            item,
            BuildDefaultSrsRules(),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "300Parvande" });

        Assert.Empty(breakdown.Indicators);
        Assert.Equal(0m, breakdown.NetPoints);
    }

    [Theory]
    [InlineData("رای اعتراض اداره صادر شده است")]
    [InlineData("رای اعتراض اداره ابلاغ شده")]
    [InlineData("رای هیات بدوی صادر شده است")]
    [InlineData("رای هیات بدوی ابلاغ شده")]
    [InlineData("اعتراض در اداره امور")]
    public void IsCaseFinalized_PreliminaryVerdictsAndActiveAppeals_ReturnsFalse(string status)
    {
        var item = new AuditorCaseRecord
        {
            CurrentStatus = status,
            FinalNoticeDateJalali = "1405-01-01",
            FinalizationSource = "اعتراض به اداره امور مالیاتی",
            DaysNoticeToFinal = 10
        };

        Assert.False(AuditorPerformanceService.IsCaseFinalized(item));
    }

    [Theory]
    [InlineData("قطعی ابلاغ شده")]
    [InlineData("قطعی صادر شده")]
    public void IsCaseFinalized_FinalizedStatuses_ReturnsTrue(string status)
    {
        var item = new AuditorCaseRecord
        {
            CurrentStatus = status,
            FinalNoticeDateJalali = "1405-01-01"
        };

        Assert.True(AuditorPerformanceService.IsCaseFinalized(item));
    }

    [Fact]
    public void CalculateIndicatorCategoryDetail_Growth_ExcludesNegativeDeclaredTax()
    {
        var rules = BuildDefaultSrsRules();
        var cases = new List<AuditorCaseRecord>
        {
            new()
            {
                CurrentStatus = "قطعی ابلاغ شده",
                DeclaredTaxAmount = -500_000_000m,
                AssessedTaxAmount = 100m
            },
            new()
            {
                CurrentStatus = "قطعی ابلاغ شده",
                DeclaredTaxAmount = 0m,
                AssessedTaxAmount = 100_000m
            }
        };

        var detail = AuditorPerformanceService.CalculateIndicatorCategoryDetail(
            "AssessmentGrowth", "Corporate300", cases, 10m, rules);

        Assert.Equal(1, detail.CaseCount);
        Assert.Equal(10m, detail.Points);
    }

    [Fact]
    public void CalculateIndicatorCategoryDetail_SpeedClampingPerCase_MatchesSumOfPerRowScores()
    {
        var rules = BuildDefaultSrsRules(allowNegativeSpeedScore: false);
        var cases = new List<AuditorCaseRecord>
        {
            new()
            {
                AuditorName = "تست",
                TaxpayerTin = "14006676789",
                CaseType = "حقوقی",
                TaxSource = "مالیات بر درآمد شرکت ها",
                CurrentStatus = "تشخیص ابلاغ شد",
                AuditorAssignmentDateJalali = "1404-01-01",
                AssessmentNoticeDateJalali = "1404-03-01",
                DaysAssignmentToNotice = 60, // 0 delay -> +10 net
                ImportanceType = "300Parvande"
            },
            new()
            {
                AuditorName = "تست",
                TaxpayerTin = "14006676789",
                CaseType = "حقوقی",
                TaxSource = "مالیات بر درآمد شرکت ها",
                CurrentStatus = "تشخیص ابلاغ شد",
                AuditorAssignmentDateJalali = "1404-01-01",
                AssessmentNoticeDateJalali = "1404-07-01",
                DaysAssignmentToNotice = 180, // 120d delay * 0.25 = 30 -> capped at 10 -> 0 net
                ImportanceType = "300Parvande"
            }
        };

        var agg = AuditorPerformanceService.CalculateIndicatorCategoryDetail(
            "IssuanceSpeed", "Corporate300", cases, 10m, rules);

        Assert.Equal(20m, agg.Points);
        Assert.Equal(10m, agg.DeductionPoints);
        Assert.Equal(10m, agg.Points - agg.DeductionPoints!.Value);

        var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "300Parvande" };
        var top300 = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "14006676789" };
        decimal sumPerRowSpeedNet = cases.Sum(c =>
        {
            var bd = AuditorPerformanceService.EvaluateSingleCaseSrs(c, rules, top300, tags);
            var s = bd.Indicators.First(i => i.IndicatorCode == "IssuanceSpeed");
            return s.Points - (s.DeductionPoints ?? 0m);
        });

        Assert.Equal(sumPerRowSpeedNet, agg.Points - agg.DeductionPoints!.Value);
    }

    [Theory]
    [InlineData("حقیقی مشارکتی", "مالیات بر ارزش افزوده", "12345678901", "VatIndividual")]
    [InlineData("حقیقی مشارکتی", "مالیات بر درآمد مشاغل", "12345678901", "BusinessIncome")]
    [InlineData("", "مالیات بر درآمد مشاغل", "12345678901", "BusinessIncome")]
    [InlineData("حقوقی", "مالیات بر درآمد شرکت ها", "14006676789", "CorporateOther")]
    public void ClassifyTaxCase_PrioritizesCaseTypeAndTaxSourceOverTinLength(
        string caseType,
        string taxSource,
        string tin,
        string expectedCategory)
    {
        var rec = new AuditorCaseRecord
        {
            CaseType = caseType,
            TaxSource = taxSource,
            TaxpayerTin = tin
        };

        var actual = AuditorPerformanceService.ClassifyTaxCase(
            rec,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "300Parvande" });

        Assert.Equal(expectedCategory, actual);
    }

    [Fact]
    public void SanitizeZeroDaySentinels_PreservesLegitimateSameDayZero_ClearsFakeZero()
    {
        var legitimate = new AuditorCaseRecord
        {
            CurrentStatus = "قطعی ابلاغ شده",
            AuditorAssignmentDateJalali = "1404-10-14",
            AssessmentNoticeDateJalali = "1404-10-14",
            FinalNoticeDateJalali = "1404-10-14",
            DaysAssignmentToNotice = 0,
            DaysAssignmentToFinal = 0,
            DaysNoticeToFinal = 0
        };
        AuditorPerformanceService.SanitizeZeroDaySentinels(legitimate);
        Assert.Equal(0, legitimate.DaysAssignmentToNotice);
        Assert.Equal(0, legitimate.DaysAssignmentToFinal);
        Assert.Equal(0, legitimate.DaysNoticeToFinal);

        var fake = new AuditorCaseRecord
        {
            CurrentStatus = "قطعی ابلاغ شده",
            AuditorAssignmentDateJalali = "1404-08-01",
            AssessmentNoticeDateJalali = "1404-10-14",
            FinalNoticeDateJalali = "1404-11-20",
            DaysAssignmentToNotice = 0,
            DaysAssignmentToFinal = 0,
            DaysNoticeToFinal = 0
        };
        AuditorPerformanceService.SanitizeZeroDaySentinels(fake);
        Assert.Null(fake.DaysAssignmentToNotice);
        Assert.Null(fake.DaysAssignmentToFinal);
        Assert.Null(fake.DaysNoticeToFinal);
    }

    [Fact]
    public void SemanticAuditFieldMapper_WithSupervisorColumns_MapsWithoutCollidingWithAuditor()
    {
        var columns = new List<CustomDatasetColumnDto>
        {
            new() { FieldName = "c_01", OriginalHeader = "نام حسابرس" },
            new() { FieldName = "c_02", OriginalHeader = "کد ملی حسابرس" },
            new() { FieldName = "c_03", OriginalHeader = "شماره ملی سرپرست" },
            new() { FieldName = "c_04", OriginalHeader = "نام سرممیز" },
            new() { FieldName = "c_05", OriginalHeader = "اداره نهایی" }
        };

        var mapper = SemanticAuditFieldMapper.FromColumns(columns);

        Assert.True(mapper.HasAuditorData);
        Assert.True(mapper.HasSupervisorData);
        Assert.Equal("c_01", mapper.AuditorNameField);
        Assert.Equal("c_02", mapper.AuditorNationalIdField);
        Assert.Equal("c_04", mapper.SupervisorNameField);
        Assert.Equal("c_03", mapper.SupervisorNationalIdField);
    }

    [Fact]
    public void SemanticAuditFieldMapper_WithOnlySupervisorColumn_DoesNotTreatAsAuditor()
    {
        var columns = new List<CustomDatasetColumnDto>
        {
            new() { FieldName = "c_01", OriginalHeader = "نام سرممیز" },
            new() { FieldName = "c_02", OriginalHeader = "شماره ملی سرپرست" }
        };

        var mapper = SemanticAuditFieldMapper.FromColumns(columns);

        Assert.True(mapper.HasSupervisorData);
        Assert.False(mapper.HasAuditorData);
        Assert.Null(mapper.AuditorNameField);
        Assert.Equal("c_01", mapper.SupervisorNameField);
        Assert.Equal("c_02", mapper.SupervisorNationalIdField);
    }

    [Fact]
    public void MapRowToAuditorCaseRecord_SupervisorMode_UsesSupervisorNameAndNationalId()
    {
        var columns = new List<CustomDatasetColumnDto>
        {
            new() { FieldName = "auditor", OriginalHeader = "نام حسابرس" },
            new() { FieldName = "auditor_nid", OriginalHeader = "کد ملی حسابرس" },
            new() { FieldName = "sup", OriginalHeader = "نام سرممیز" },
            new() { FieldName = "sup_nid", OriginalHeader = "شماره ملی سرپرست" },
            new() { FieldName = "office", OriginalHeader = "اداره نهایی" }
        };

        var mapper = SemanticAuditFieldMapper.FromColumns(columns);
        var row = new Dictionary<string, object?>
        {
            ["auditor"] = "غلامرضا محمدی",
            ["auditor_nid"] = "1882256212",
            ["sup"] = "جعفر افتخار",
            ["sup_nid"] = "1880896370",
            ["office"] = "۱۶۰۹ اهواز"
        };

        var rec = AuditorPerformanceService.MapRowToAuditorCaseRecord(
            field => row.TryGetValue(field, out var v) ? v : null,
            mapper,
            mapper.SupervisorNameField!,
            isOfficeMode: false,
            isSupervisorMode: true);

        Assert.NotNull(rec);
        Assert.Equal("جعفر افتخار", rec!.AuditorName);
        Assert.Equal("1880896370", rec.AuditorNationalId);
        Assert.Equal("۱۶۰۹ اهواز", rec.FinalOfficeName);
    }

    [Fact]
    public void ResolveCapabilities_WithSupervisorColumn_SetsHasSupervisorDataTrue()
    {
        var cfg = new CustomDatasetConfigJsonDto
        {
            SourceType = "SqlServer",
            Columns = new List<CustomDatasetColumnDto>
            {
                new() { FieldName = "c_01", OriginalHeader = "نام حسابرس", PersianLabel = "نام حسابرس" },
                new() { FieldName = "c_02", OriginalHeader = "نام سرممیز", PersianLabel = "نام سرممیز" }
            }
        };

        var report = TaxSummary.Domain.Entities.ReportDefinition.Create(
            "REP_SQL_SUP",
            "گزارش تست سرممیز",
            "توضیح",
            TaxSummary.Domain.Enums.ReportDomainSource.TaxAudit,
            TaxSummary.Domain.Enums.ReportCategory.Operational,
            TaxSummary.Domain.Enums.ReportType.Tabular,
            System.Text.Json.JsonSerializer.Serialize(cfg));

        var caps = ExecutiveReportingService.ResolveCapabilities(report, "SqlServer", report.ConfigurationJson, null);

        Assert.True(caps.HasSupervisorData);
    }

    [Theory]
    [InlineData("1405-02-13", 1405, 2)]
    [InlineData("1405/03/26", 1405, 3)]
    [InlineData("۱۴۰۵/۰۷/۰۹", 1405, 7)]
    [InlineData("1404-12-29 14:30:00", 1404, 12)]
    [InlineData("2026-05-03", 1405, 2)]
    public void JalaliMonthFilterHelper_TryParseJalaliYearMonth_HandlesFormatsAndGregorian(string raw, int expectedYear, int expectedMonth)
    {
        var ok = JalaliMonthFilterHelper.TryParseJalaliYearMonth(raw, out int y, out int m);

        Assert.True(ok);
        Assert.Equal(expectedYear, y);
        Assert.Equal(expectedMonth, m);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("invalid-date")]
    public void JalaliMonthFilterHelper_TryParseJalaliYearMonth_RejectsInvalidInputs(string? raw)
    {
        Assert.False(JalaliMonthFilterHelper.TryParseJalaliYearMonth(raw, out _, out _));
        Assert.False(JalaliMonthFilterHelper.MatchesPeriod(raw, 1405, 2));
        Assert.True(JalaliMonthFilterHelper.MatchesPeriod(raw, null, null));
    }

    [Fact]
    public void JalaliMonthFilterHelper_GetMonthDateRange_HandlesLeapAndNonLeapEsfand()
    {
        Assert.Equal(("1403/12/01", "1403/12/30"), JalaliMonthFilterHelper.GetMonthDateRange(1403, 12));
        Assert.Equal(("1404/12/01", "1404/12/29"), JalaliMonthFilterHelper.GetMonthDateRange(1404, 12));
        Assert.Equal(("1405/02/01", "1405/02/31"), JalaliMonthFilterHelper.GetMonthDateRange(1405, 2));
        Assert.Equal("اردیبهشت ۱۴۰۵", JalaliMonthFilterHelper.FormatPeriodLabelFa(1405, 2));
    }

    [Fact]
    public void SemanticAuditFieldMapper_PrefersIssuanceDateOverServedDate_RegardlessOfColumnOrder()
    {
        var columns = new List<CustomDatasetColumnDto>
        {
            new() { FieldName = "c_served_notice", OriginalHeader = "تاریخ ابلاغ برگ تشخیص" },
            new() { FieldName = "c_issue_notice", OriginalHeader = "تاریخ صدور برگ تشخیص" },
            new() { FieldName = "c_served_final", OriginalHeader = "تاریخ ابلاغ قطعی" },
            new() { FieldName = "c_issue_final", OriginalHeader = "تاریخ صدور قطعی" },
        };

        var mapper = SemanticAuditFieldMapper.FromColumns(columns);

        Assert.Equal("c_issue_notice", mapper.NoticeDateField);
        Assert.Equal("c_issue_final", mapper.FinalNoticeDateField);
    }

    [Fact]
    public void IsAssessmentMonthIndicator_MatchesAuthoritativeMonthlyMapping()
    {
        Assert.True(AuditorPerformanceService.IsAssessmentMonthIndicator("AssessmentsIssued"));
        Assert.True(AuditorPerformanceService.IsAssessmentMonthIndicator("AssessmentGrowth"));
        Assert.True(AuditorPerformanceService.IsAssessmentMonthIndicator("IssuanceSpeed"));

        Assert.False(AuditorPerformanceService.IsAssessmentMonthIndicator("FinalizedAssessments"));
        Assert.False(AuditorPerformanceService.IsAssessmentMonthIndicator("TaxpayerAcceptance"));
        Assert.False(AuditorPerformanceService.IsAssessmentMonthIndicator("Article238Agreements"));
        Assert.False(AuditorPerformanceService.IsAssessmentMonthIndicator("TaxAdjustment"));
        Assert.False(AuditorPerformanceService.IsAssessmentMonthIndicator("FinalizationSpeed"));
    }

    [Fact]
    public void ResolveCapabilities_WithAuditorAndOfficeColumns_SetsHasOfficeDataTrueAndKeepsAuditorActorType()
    {
        var cfg = new CustomDatasetConfigJsonDto
        {
            SourceType = "Excel",
            Columns = new List<CustomDatasetColumnDto>
            {
                new() { FieldName = "c_01", OriginalHeader = "نام حسابرس", PersianLabel = "نام حسابرس" },
                new() { FieldName = "c_02", OriginalHeader = "نام اداره سنیم", PersianLabel = "نام اداره سنیم" }
            }
        };

        var report = TaxSummary.Domain.Entities.ReportDefinition.Create(
            "REP_SQL_OFF",
            "گزارش تست اداره",
            "توضیح",
            TaxSummary.Domain.Enums.ReportDomainSource.TaxAudit,
            TaxSummary.Domain.Enums.ReportCategory.Operational,
            TaxSummary.Domain.Enums.ReportType.Tabular,
            System.Text.Json.JsonSerializer.Serialize(cfg));

        var caps = ExecutiveReportingService.ResolveCapabilities(report, "Excel", report.ConfigurationJson, null);

        Assert.True(caps.HasOfficeData);
        Assert.Equal("auditor", caps.ActorType);
    }

    [Fact]
    public void MapRowToAuditorCaseRecord_OfficeMode_UsesOfficeAsActorAndClearsNationalId()
    {
        var columns = new List<CustomDatasetColumnDto>
        {
            new() { FieldName = "auditor", OriginalHeader = "نام حسابرس" },
            new() { FieldName = "auditor_nid", OriginalHeader = "کد ملی حسابرس" },
            new() { FieldName = "office", OriginalHeader = "نام اداره سنیم" }
        };

        var mapper = SemanticAuditFieldMapper.FromColumns(columns);
        var row = new Dictionary<string, object?>
        {
            ["auditor"] = "غلامرضا محمدی",
            ["auditor_nid"] = "1882256212",
            ["office"] = "۱۶۰۹ اهواز"
        };

        var rec = AuditorPerformanceService.MapRowToAuditorCaseRecord(
            field => row.TryGetValue(field, out var v) ? v : null,
            mapper,
            mapper.OfficeNameField!,
            isOfficeMode: true,
            isSupervisorMode: false);

        Assert.NotNull(rec);
        Assert.Equal("۱۶۰۹ اهواز", rec!.AuditorName);
        Assert.Equal("۱۶۰۹ اهواز", rec.FinalOfficeName);
        Assert.Null(rec.AuditorNationalId);
    }
}

