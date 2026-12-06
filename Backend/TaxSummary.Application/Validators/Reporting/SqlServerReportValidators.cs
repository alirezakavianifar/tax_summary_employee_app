using FluentValidation;
using TaxSummary.Application.DTOs.Reporting;

namespace TaxSummary.Application.Validators.Reporting;

public class SaveSqlConnectionRequestValidator : AbstractValidator<SaveSqlConnectionRequestDto>
{
    public SaveSqlConnectionRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("وارد کردن نام اتصال الزامی است.")
            .MaximumLength(150).WithMessage("نام اتصال نمی‌تواند بیش از ۱۵۰ کاراکتر باشد.");

        RuleFor(x => x.ServerAddress)
            .NotEmpty().WithMessage("وارد کردن آدرس سرور SQL Server الزامی است.")
            .MaximumLength(255).WithMessage("آدرس سرور نمی‌تواند بیش از ۲۵۵ کاراکتر باشد.");

        RuleFor(x => x.Port)
            .InclusiveBetween(1, 65535)
            .When(x => x.Port.HasValue)
            .WithMessage("شماره پورت باید بین ۱ تا ۶۵۵۳۵ باشد.");

        RuleFor(x => x.DatabaseName)
            .NotEmpty().WithMessage("وارد کردن نام پایگاه داده الزامی است.")
            .MaximumLength(150).WithMessage("نام پایگاه داده نمی‌تواند بیش از ۱۵۰ کاراکتر باشد.");

        RuleFor(x => x.AuthType)
            .Must(a => string.Equals(a, "SqlAuth", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(a, "WindowsAuth", StringComparison.OrdinalIgnoreCase))
            .WithMessage("نوع احراز هویت باید SqlAuth یا WindowsAuth باشد.");

        RuleFor(x => x.Username)
            .NotEmpty()
            .When(x => !string.Equals(x.AuthType, "WindowsAuth", StringComparison.OrdinalIgnoreCase))
            .WithMessage("در احراز هویت SQL Server وارد کردن نام کاربری الزامی است.");

        RuleFor(x => x.ConnectionTimeoutSeconds)
            .InclusiveBetween(5, 60)
            .WithMessage("زمان انتظار اتصال باید بین ۵ تا ۶۰ ثانیه باشد.");
    }
}

public class CreateSqlServerReportRequestValidator : AbstractValidator<CreateSqlServerReportRequestDto>
{
    public CreateSqlServerReportRequestValidator()
    {
        RuleFor(x => x.ConnectionId)
            .NotEmpty().WithMessage("انتخاب اتصال SQL Server الزامی است.");

        RuleFor(x => x.SchemaName)
            .NotEmpty()
            .When(x => !string.Equals(x.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase))
            .WithMessage("نام اسکیما الزامی است.");

        RuleFor(x => x.ObjectName)
            .NotEmpty()
            .When(x => !string.Equals(x.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase))
            .WithMessage("انتخاب جدول یا نمای SQL Server الزامی است.");

        RuleFor(x => x.CustomSqlQuery)
            .NotEmpty()
            .When(x => string.Equals(x.QueryMode, "CustomSelect", StringComparison.OrdinalIgnoreCase))
            .WithMessage("در حالت کوئری سفارشی وارد کردن دستور SELECT الزامی است.");

        RuleFor(x => x.ReportCode)
            .NotEmpty().WithMessage("کد یکتای گزارش الزامی است.")
            .Matches(@"^[A-Za-z0-9_]{3,64}$")
            .WithMessage("کد گزارش باید صرفاً شامل حروف لاتین، ارقام و خط زیر باشد (۳ تا ۶۴ کاراکتر).");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("عنوان گزارش نمی‌تواند خالی باشد.")
            .MaximumLength(256).WithMessage("عنوان گزارش نمی‌تواند بیش از ۲۵۶ کاراکتر باشد.");

        RuleFor(x => x.DomainSource)
            .GreaterThan(0).WithMessage("انتخاب دسته‌بندی موضوعی گزارش الزامی است.");

        RuleFor(x => x.Columns)
            .NotEmpty().WithMessage("حداقل یک ستون برای گزارش باید تعریف شود.");

        When(x => x.RowEditPolicy != null && x.RowEditPolicy.Enabled, () =>
        {
            RuleFor(x => x.QueryMode)
                .Must(m => string.Equals(m, "TableOrView", StringComparison.OrdinalIgnoreCase))
                .WithMessage("امکان ویرایش سطرها فقط برای جداول مستقیم پایگاه داده مجاز است.");

            RuleFor(x => x.ObjectType)
                .Must(t => string.Equals(t, "TABLE", StringComparison.OrdinalIgnoreCase))
                .WithMessage("امکان تغییر سطرها فقط برای جداول (Table) پشتیبانی می‌شود.");

            RuleFor(x => x.RowEditPolicy!)
                .Must(p => p.AllowUpdate || p.AllowInsert || p.AllowDelete)
                .WithMessage("حداقل یکی از مجوزهای ویرایش، افزودن یا حذف سطر باید انتخاب شود.");
        });
    }
}

public class UpdateSqlRowRequestValidator : AbstractValidator<UpdateSqlRowRequestDto>
{
    public UpdateSqlRowRequestValidator()
    {
        RuleFor(x => x.KeyValues)
            .NotEmpty().WithMessage("شناسه کلید اصلی سطر برای ویرایش الزامی است.");

        RuleFor(x => x.Changes)
            .NotEmpty().WithMessage("هیچ فیلدی برای به‌روزرسانی ارسال نشده است.");
    }
}

public class InsertSqlRowRequestValidator : AbstractValidator<InsertSqlRowRequestDto>
{
    public InsertSqlRowRequestValidator()
    {
        RuleFor(x => x.Values)
            .NotEmpty().WithMessage("مقادیر سطر جدید نمی‌تواند خالی باشد.");
    }
}

public class DeleteSqlRowRequestValidator : AbstractValidator<DeleteSqlRowRequestDto>
{
    public DeleteSqlRowRequestValidator()
    {
        RuleFor(x => x.KeyValues)
            .NotEmpty().WithMessage("شناسه کلید اصلی سطر برای حذف الزامی است.");
    }
}
