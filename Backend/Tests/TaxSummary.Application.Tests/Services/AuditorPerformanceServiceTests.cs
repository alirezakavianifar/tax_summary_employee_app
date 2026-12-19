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
}

