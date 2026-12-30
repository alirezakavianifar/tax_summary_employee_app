using Microsoft.EntityFrameworkCore;
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.Entities.Reporting;
using TaxSummary.Domain.Entities.TaxDebt;

namespace TaxSummary.Infrastructure.Data;

/// <summary>
/// Database context for Tax Summary application
/// </summary>
public class TaxSummaryDbContext : DbContext
{
    public TaxSummaryDbContext(DbContextOptions<TaxSummaryDbContext> options)
        : base(options)
    {
    }

    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<AdministrativeStatus> AdministrativeStatuses => Set<AdministrativeStatus>();
    public DbSet<PerformanceCapability> PerformanceCapabilities => Set<PerformanceCapability>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();
    public DbSet<PayrollCycle> PayrollCycles => Set<PayrollCycle>();
    public DbSet<PayrollDepartmentEntry> PayrollDepartmentEntries => Set<PayrollDepartmentEntry>();
    public DbSet<PayrollWorkflowStep> PayrollWorkflowSteps => Set<PayrollWorkflowStep>();
    public DbSet<PayrollDepartmentApprovalAction> PayrollDepartmentApprovalActions => Set<PayrollDepartmentApprovalAction>();
    public DbSet<PayrollValidationRules> PayrollValidationRules => Set<PayrollValidationRules>();
    public DbSet<PayrollCycleTableConfig> PayrollCycleTableConfigs => Set<PayrollCycleTableConfig>();
    public DbSet<PayrollEmployeeItem> PayrollEmployeeItems => Set<PayrollEmployeeItem>();
    public DbSet<Office> Offices => Set<Office>();
    public DbSet<UserOffice> UserOffices => Set<UserOffice>();

    // Tax Refund System DbSets
    public DbSet<TaxRefundCase> TaxRefundCases => Set<TaxRefundCase>();
    public DbSet<TaxRefundReceipt> TaxRefundReceipts => Set<TaxRefundReceipt>();
    public DbSet<RefundableReceiptAllocation> RefundableReceiptAllocations => Set<RefundableReceiptAllocation>();
    public DbSet<TaxRefundLetter> TaxRefundLetters => Set<TaxRefundLetter>();
    public DbSet<TaxRefundApprovalAction> TaxRefundApprovalActions => Set<TaxRefundApprovalAction>();
    public DbSet<TaxRefundDocument> TaxRefundDocuments => Set<TaxRefundDocument>();

    // System & Navigation Configuration DbSets
    public DbSet<MenuSetting> MenuSettings => Set<MenuSetting>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<TaxSource> TaxSources => Set<TaxSource>();
    public DbSet<TaxFinalityStage> FinalityStages => Set<TaxFinalityStage>();
    public DbSet<RefundWorkflowStep> RefundWorkflowSteps => Set<RefundWorkflowStep>();

    // Audit Logging
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<LlmInteractionLog> LlmInteractionLogs => Set<LlmInteractionLog>();
    public DbSet<LlmEmbeddingEntry> LlmEmbeddingEntries => Set<LlmEmbeddingEntry>();

    // Reporting & BI Subsystem DbSets
    public DbSet<ReportDomainCategory> ReportCategories => Set<ReportDomainCategory>();
    public DbSet<ReportDefinition> ReportDefinitions => Set<ReportDefinition>();
    public DbSet<UserReportView> UserReportViews => Set<UserReportView>();
    public DbSet<SavedReportPreset> SavedReportPresets => Set<SavedReportPreset>();
    public DbSet<ReportExecutionLog> ReportExecutionLogs => Set<ReportExecutionLog>();
    public DbSet<SanimAuditAssessment> SanimAuditAssessments => Set<SanimAuditAssessment>();
    public DbSet<AuditorPerformanceMetricDefinition> AuditorPerformanceMetricDefinitions => Set<AuditorPerformanceMetricDefinition>();
    public DbSet<AuditorEvaluationRuleSet> AuditorEvaluationRuleSets => Set<AuditorEvaluationRuleSet>();
    public DbSet<ExternalSqlConnection> ExternalSqlConnections => Set<ExternalSqlConnection>();

    // Tax Debt & Statement Analysis Subsystem DbSets
    public DbSet<TaxStatementDossier> TaxStatementDossiers => Set<TaxStatementDossier>();
    public DbSet<TaxStatementEntry> TaxStatementEntries => Set<TaxStatementEntry>();
    public DbSet<TaxSqlStatementSource> TaxSqlStatementSources => Set<TaxSqlStatementSource>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Apply all entity configurations from this assembly
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TaxSummaryDbContext).Assembly);
    }
}
