using TaxSummary.Domain.Entities;

namespace TaxSummary.Domain.Common;

/// <summary>
/// Default bottom-up organizational role tree for the Payroll approval workflow.
/// پیکربندی پیش‌فرض درخت نقش‌ها (از پایین‌ترین نقش به بالاترین نقش) برای گردش کار حقوق و اضافه کار
/// </summary>
public static class DefaultPayrollWorkflowSteps
{
    public static List<PayrollWorkflowStep> GetDefaults()
    {
        return new List<PayrollWorkflowStep>
        {
            PayrollWorkflowStep.Create(
                stepKey: "Expert",
                title: "کارشناس (ممیز مالیاتی)",
                description: "تکمیل یا بررسی اولیه اطلاعات کارشناسی در سطح کارمند / ممیز مالیاتی",
                stepOrder: 10,
                isEnabled: false,
                isMandatory: false,
                allowedRoles: "Expert,Auditor"
            ),
            PayrollWorkflowStep.Create(
                stepKey: "GroupHead",
                title: "رئیس گروه مالیاتی",
                description: "بازبینی و تایید لیست در سطح گروه مالیاتی پیش از ارسال به رئیس اداره",
                stepOrder: 20,
                isEnabled: false,
                isMandatory: false,
                allowedRoles: "GroupHead"
            ),
            PayrollWorkflowStep.Create(
                stepKey: "OfficeHead",
                title: "رئیس اداره امور مالیاتی",
                description: "تنظیم، کنترل سقف‌ها و ارسال نهایی کاربرگ حقوق و اضافه کار اداره",
                stepOrder: 30,
                isEnabled: true,
                isMandatory: false,
                allowedRoles: "OfficeHead"
            ),
            PayrollWorkflowStep.Create(
                stepKey: "Manager",
                title: "معاونت / مدیر",
                description: "بررسی، کنترل بودجه و تایید میانی کاربرگ در سطح معاونت اداره",
                stepOrder: 40,
                isEnabled: true,
                isMandatory: false,
                allowedRoles: "Manager"
            ),
            PayrollWorkflowStep.Create(
                stepKey: "DirectorGeneral",
                title: "مدیر کل امور مالیاتی",
                description: "تایید نهایی دفتر مدیریت کل و ارجاع به مراحل پرداخت",
                stepOrder: 50,
                isEnabled: true,
                isMandatory: false,
                allowedRoles: "DirectorGeneral"
            ),
            PayrollWorkflowStep.Create(
                stepKey: "Treasury",
                title: "ذیحساب",
                description: "کنترل نهایی مالی و تایید پرداخت توسط اداره کل امور مالی و ذیحسابی",
                stepOrder: 60,
                isEnabled: false,
                isMandatory: false,
                allowedRoles: "Treasury"
            )
        };
    }
}
