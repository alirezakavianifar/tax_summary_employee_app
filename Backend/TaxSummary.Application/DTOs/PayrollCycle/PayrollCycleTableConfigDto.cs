namespace TaxSummary.Application.DTOs.PayrollCycle;

public class PayrollCycleColumnConfigDto
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public bool Visible { get; set; } = true;
}

public class PayrollCycleKpiBindingDto
{
    public string Label { get; set; } = string.Empty;
    public string SourceColumn { get; set; } = string.Empty; // totalOvertime | totalWelfare | baseOvertimeCap | baseWelfareCap | combinedOtWelfare
}

public class PayrollCycleTableConfigDto
{
    public List<PayrollCycleColumnConfigDto> Columns { get; set; } = new();
    public PayrollCycleKpiBindingDto OvertimeKpi { get; set; } = new() { Label = "اضافه کار", SourceColumn = "totalOvertime" };
    public PayrollCycleKpiBindingDto WelfareKpi { get; set; } = new() { Label = "رفاهی", SourceColumn = "totalWelfare" };

    public static PayrollCycleTableConfigDto CreateDefault() => new()
    {
        Columns = new List<PayrollCycleColumnConfigDto>
        {
            new() { Key = "departmentName", Label = "نام اداره / کاربرگ", Visible = true },
            new() { Key = "status", Label = "وضعیت", Visible = true },
            new() { Key = "employeeCount", Label = "تعداد نفرات", Visible = true },
            new() { Key = "baseBudgetCap", Label = "سقف اضافه کار (ریال)", Visible = true },
            new() { Key = "baseWelfareCap", Label = "سقف رفاهی (ریال)", Visible = true },
            new() { Key = "totalOvertime", Label = "جمع اضافه کار (ریال)", Visible = true },
            new() { Key = "totalWelfare", Label = "جمع رفاهی (ریال)", Visible = true },
            new() { Key = "totalBonus", Label = "جمع پاداش تخصیصی (ریال)", Visible = true },
            new() { Key = "submissions", Label = "ارسال و تاییدات", Visible = true },
            new() { Key = "actions", Label = "عملیات", Visible = true },
        },
        OvertimeKpi = new PayrollCycleKpiBindingDto { Label = "اضافه کار", SourceColumn = "totalOvertime" },
        WelfareKpi = new PayrollCycleKpiBindingDto { Label = "رفاهی", SourceColumn = "totalWelfare" }
    };
}
