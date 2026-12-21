using FluentValidation;
using TaxSummary.Application.DTOs.TaxDebt;

namespace TaxSummary.Application.Validators;

public class UpdateTaxStatementIdentityValidator : AbstractValidator<UpdateTaxStatementIdentityDto>
{
    public UpdateTaxStatementIdentityValidator()
    {
        RuleFor(x => x.TaxpayerName)
            .NotEmpty().WithMessage("وارد کردن نام مؤدی یا شرکت الزامی است.")
            .MaximumLength(250).WithMessage("نام مؤدی نباید بیشتر از ۲۵۰ کاراکتر باشد.");

        RuleFor(x => x.NationalId)
            .MaximumLength(30).WithMessage("شناسه / شماره ملی نباید بیشتر از ۳۰ کاراکتر باشد.");

        RuleFor(x => x.EconomicCode)
            .MaximumLength(30).WithMessage("کد اقتصادی نباید بیشتر از ۳۰ کاراکتر باشد.");

        RuleFor(x => x.TaxSource)
            .MaximumLength(250).WithMessage("منبع مالیاتی نباید بیشتر از ۲۵۰ کاراکتر باشد.");

        RuleFor(x => x.TaxOffice)
            .MaximumLength(250).WithMessage("نام اداره امور مالیاتی نباید بیشتر از ۲۵۰ کاراکتر باشد.");
    }
}

public class SqlStatementImportRequestValidator : AbstractValidator<SqlStatementImportRequestDto>
{
    public SqlStatementImportRequestValidator()
    {
        RuleFor(x => x.ConnectionId)
            .NotEmpty().WithMessage("انتخاب اتصال SQL Server الزامی است.");

        RuleFor(x => x.QueryMode)
            .Must(m => string.Equals(m, "TableOrView", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(m, "CustomSelect", StringComparison.OrdinalIgnoreCase))
            .WithMessage("حالت کوئری باید TableOrView یا CustomSelect باشد.");

        RuleFor(x => x.ObjectName)
            .NotEmpty()
            .When(x => string.Equals(x.QueryMode, "TableOrView", StringComparison.OrdinalIgnoreCase))
            .WithMessage("انتخاب جدول یا نمای SQL Server الزامی است.");

        RuleFor(x => x.CustomSqlQuery)
            .NotEmpty()
            .When(x => string.Equals(x.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase))
            .WithMessage("متن کوئری SELECT الزامی است.");

        RuleFor(x => x.ColumnMapping)
            .NotNull().WithMessage("نگاشت ستون‌های SQL الزامی است.")
            .Must(m => m.ContainsKey("amount") || (m.ContainsKey("debit") && m.ContainsKey("credit")) || m.ContainsKey("debit") || m.ContainsKey("credit"))
            .WithMessage("حداقل یکی از ستون‌های «مبلغ» یا «بدهکار / بستانکار» باید نگاشت شود.");

        RuleFor(x => x.MaxRows)
            .InclusiveBetween(0, 500000)
            .WithMessage("حداکثر تعداد ردیف باید ۰ (همه ردیف‌ها) یا بین ۱ تا ۵۰۰,۰۰۰ باشد.");
    }
}

public class SaveTaxSqlStatementSourceValidator : AbstractValidator<SaveTaxSqlStatementSourceDto>
{
    public SaveTaxSqlStatementSourceValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("وارد کردن عنوان منبع SQL الزامی است.")
            .MaximumLength(200).WithMessage("عنوان منبع SQL نباید بیشتر از ۲۰۰ کاراکتر باشد.");

        RuleFor(x => x.ConnectionId)
            .NotEmpty().WithMessage("انتخاب اتصال SQL Server الزامی است.");

        RuleFor(x => x.ColumnMapping)
            .NotNull().WithMessage("نگاشت ستون‌ها الزامی است.")
            .Must(m => m.ContainsKey("nationalId") && !string.IsNullOrWhiteSpace(m["nationalId"]))
            .WithMessage("برای دایرکتوری و بروزرسانی بر اساس شناسه ملی، نگاشت ستون «شناسه ملی» الزامی است.");
    }
}

public class ExecuteSqlSyncFromExcelValidator : AbstractValidator<ExecuteSqlSyncFromExcelRequestDto>
{
    public ExecuteSqlSyncFromExcelValidator()
    {
        RuleFor(x => x.SqlSourceId)
            .NotEmpty().WithMessage("انتخاب منبع جدول SQL Server الزامی است.");

        RuleFor(x => x.ConfirmedNationalIds)
            .NotEmpty().WithMessage("حداقل یک شناسه ملی برای بروزرسانی باید انتخاب شود.");

        RuleFor(x => x.Entries)
            .NotEmpty().WithMessage("هیچ ردیفی برای بروزرسانی وجود ندارد.");
    }
}
