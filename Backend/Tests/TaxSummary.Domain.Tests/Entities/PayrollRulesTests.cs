using System;
using System.Linq;
using TaxSummary.Domain.Entities;
using Xunit;

namespace TaxSummary.Domain.Tests.Entities;

public class PayrollRulesTests
{
    [Fact]
    public void UpdateAdjustments_WelfareRateExceeding100_ThrowsArgumentException()
    {
        // Arrange
        var item = PayrollEmployeeItem.Create(
            Guid.NewGuid(),
            "1001",
            "احمد رضایی",
            initialOvertimeRate: 100,
            initialWelfareRate: 80,
            baseOvertimeAmount: 1000000,
            baseWelfareAmount: 2000000,
            isLaborPosition: false
        );

        // Act & Assert
        var ex = Assert.Throws<ArgumentException>(() =>
            item.UpdateAdjustments(
                adjustedOvertimeRate: 120,
                adjustedWelfareRate: 105, // > 100%
                officerNotes: "تست",
                isExcluded: false,
                isRatedProcess: true
            ));

        Assert.Contains("حداکثر درصد رفاهی مجاز ۱۰۰٪ می‌باشد", ex.Message);
    }

    [Fact]
    public void UpdateAdjustments_WelfareRate100_Succeeds()
    {
        // Arrange
        var item = PayrollEmployeeItem.Create(
            Guid.NewGuid(),
            "1001",
            "احمد رضایی",
            initialOvertimeRate: 100,
            initialWelfareRate: 80,
            baseOvertimeAmount: 1000000,
            baseWelfareAmount: 2000000,
            isLaborPosition: false
        );

        // Act
        item.UpdateAdjustments(
            adjustedOvertimeRate: 120,
            adjustedWelfareRate: 100,
            officerNotes: null,
            isExcluded: false,
            isRatedProcess: true
        );

        // Assert
        Assert.Equal(100, item.AdjustedWelfareRate);
        Assert.Equal(2000000, item.CalculatedWelfareAmount);
    }

    [Fact]
    public void UpdateAdjustments_LaborPosition_OvertimeExceeding120_ThrowsArgumentException()
    {
        // Arrange
        var item = PayrollEmployeeItem.Create(
            Guid.NewGuid(),
            "1002",
            "علی کارگر",
            initialOvertimeRate: 100,
            initialWelfareRate: 50,
            baseOvertimeAmount: 500000,
            baseWelfareAmount: 1000000,
            isLaborPosition: true,
            maxOvertimeLimit: 120
        );

        // Act & Assert: Entering 125h for labor position must throw
        var ex = Assert.Throws<ArgumentException>(() =>
            item.UpdateAdjustments(
                adjustedOvertimeRate: 125,
                adjustedWelfareRate: 50,
                officerNotes: "تست مشاغل کارگری",
                isExcluded: false,
                isRatedProcess: true
            ));

        Assert.Contains("مشاغل کارگری", ex.Message);
        Assert.Contains("120", ex.Message);
    }

    [Fact]
    public void UpdateAdjustments_LaborPosition_Overtime120_Succeeds()
    {
        // Arrange
        var item = PayrollEmployeeItem.Create(
            Guid.NewGuid(),
            "1002",
            "علی کارگر",
            initialOvertimeRate: 100,
            initialWelfareRate: 50,
            baseOvertimeAmount: 500000,
            baseWelfareAmount: 1000000,
            isLaborPosition: true,
            maxOvertimeLimit: 120
        );

        // Act
        item.UpdateAdjustments(
            adjustedOvertimeRate: 120,
            adjustedWelfareRate: 50,
            officerNotes: null,
            isExcluded: false,
            isRatedProcess: true
        );

        // Assert
        Assert.Equal(120, item.AdjustedOvertimeRate);
        Assert.Equal(60000000, item.CalculatedOvertimeAmount);
    }

    [Fact]
    public void UpdateAdjustments_StandardPosition_OvertimeExceeding175_ThrowsArgumentException()
    {
        // Arrange
        var item = PayrollEmployeeItem.Create(
            Guid.NewGuid(),
            "1003",
            "مریم حسینی",
            initialOvertimeRate: 150,
            initialWelfareRate: 70,
            baseOvertimeAmount: 800000,
            baseWelfareAmount: 1500000,
            isLaborPosition: false,
            maxOvertimeLimit: 175
        );

        // Act & Assert: Entering 176h for standard employee must throw
        var ex = Assert.Throws<ArgumentException>(() =>
            item.UpdateAdjustments(
                adjustedOvertimeRate: 176,
                adjustedWelfareRate: 70,
                officerNotes: "اضافه کار مازاد",
                isExcluded: false,
                isRatedProcess: true
            ));

        Assert.Contains("175", ex.Message);
    }

    [Fact]
    public void UpdateAdjustments_BonusExceedingPositionCap_ThrowsArgumentException()
    {
        // Arrange
        var item = PayrollEmployeeItem.Create(
            Guid.NewGuid(),
            "1004",
            "رضا کارشناس",
            baseBonusAmount: 50000000,
            positionTier: PositionTier.SeniorExpert,
            maxBonusLimit: 60000000
        );

        // Act & Assert: entering 65,000,000 when cap is 60,000,000
        var ex = Assert.Throws<ArgumentException>(() =>
            item.UpdateAdjustments(
                adjustedOvertimeRate: null,
                adjustedWelfareRate: null,
                officerNotes: "پاداش",
                isExcluded: false,
                isRatedProcess: false,
                adjustedBonusAmount: 65000000
            ));

        Assert.Contains("کارشناس ارشد", ex.Message);
        Assert.Contains("60,000,000", ex.Message);
    }

    [Fact]
    public void ValidateDepartmentLimits_OvertimeExceedingCap_ThrowsInvalidOperationException()
    {
        // Arrange: Dept with BaseOvertimeCap of 100,000,000
        var dept = PayrollDepartmentEntry.Create(Guid.NewGuid(), "اداره امور مالیاتی", baseOvertimeCap: 100000000);
        var item1 = PayrollEmployeeItem.Create(dept.Id, "101", "کارمند ۱", baseOvertimeAmount: 2000000);
        var item2 = PayrollEmployeeItem.Create(dept.Id, "102", "کارمند ۲", baseOvertimeAmount: 1800000);
        
        item1.UpdateAdjustments(30, 0, null, false, true); // calculated: 60,000,000
        item2.UpdateAdjustments(30, 0, null, false, true); // calculated: 54,000,000
        dept.Items.Add(item1);
        dept.Items.Add(item2);

        // Act & Assert: Total = 114,000,000 > 100,000,000 cap
        var ex = Assert.Throws<InvalidOperationException>(() =>
            dept.ValidateDepartmentLimits("OvertimeWelfareRated"));

        Assert.Contains("مجموع اضافه کار", ex.Message);
    }

    [Fact]
    public void ValidateDepartmentLimits_OvertimeHoursExceedingQuota_PassesIfWithinPriceCap()
    {
        // Base hours quota: 60h per person. Dept total cap = 120h (60h * 2 people)
        var dept = PayrollDepartmentEntry.Create(Guid.NewGuid(), "اداره امور مالیاتی", baseOvertimeCap: 120);
        // item1: 500,000/hr, base: 60h -> 30,000,000 base price
        var item1 = PayrollEmployeeItem.Create(dept.Id, "101", "کارمند ۱", initialOvertimeRate: 500000, baseOvertimeAmount: 60);
        // item2: 1,000,000/hr, base: 60h -> 60,000,000 base price. Dept Price Cap = 90,000,000
        var item2 = PayrollEmployeeItem.Create(dept.Id, "102", "کارمند ۲", initialOvertimeRate: 1000000, baseOvertimeAmount: 60);
        
        dept.Items.Add(item1);
        dept.Items.Add(item2);

        // Adjust hours: Item1 gets 80h (40,000,000), Item2 gets 45h (45,000,000)
        // Total hours = 125h > 120h cap! BUT Total price = 85,000,000 <= 90,000,000 Price Cap
        item1.UpdateAdjustments(80, 0, null, false, true);
        item2.UpdateAdjustments(45, 0, null, false, true);

        // Validation should succeed because validation is based on PRICE, not hours!
        dept.ValidateDepartmentLimits("OvertimeWelfareRated");
        Assert.Equal(85000000, dept.Items.Sum(i => i.CalculatedOvertimeAmount));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(15)]
    [InlineData(29)]
    public void UpdateAdjustments_OvertimeBetween1And29_Succeeds(double validRate)
    {
        var item = PayrollEmployeeItem.Create(
            Guid.NewGuid(),
            "1005",
            "احمد کارمند",
            baseOvertimeAmount: 1000000
        );

        item.UpdateAdjustments(
            adjustedOvertimeRate: validRate,
            adjustedWelfareRate: 50,
            officerNotes: null,
            isExcluded: false,
            isRatedProcess: true
        );

        Assert.Equal(validRate, item.AdjustedOvertimeRate);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(120)]
    public void UpdateAdjustments_OvertimeAllowedValues_Succeeds(double validRate)
    {
        var item = PayrollEmployeeItem.Create(
            Guid.NewGuid(),
            "1006",
            "سعید کارمند",
            baseOvertimeAmount: 1000000
        );

        item.UpdateAdjustments(
            adjustedOvertimeRate: validRate,
            adjustedWelfareRate: 50,
            officerNotes: null,
            isExcluded: false,
            isRatedProcess: true
        );

        Assert.Equal(validRate, item.AdjustedOvertimeRate);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(29)]
    public void UpdateAdjustments_WelfareBetween1And29_Succeeds(double validRate)
    {
        var item = PayrollEmployeeItem.Create(
            Guid.NewGuid(),
            "1007",
            "سارا کارمند",
            baseWelfareAmount: 50000000
        );

        item.UpdateAdjustments(
            adjustedOvertimeRate: 50,
            adjustedWelfareRate: validRate,
            officerNotes: null,
            isExcluded: false,
            isRatedProcess: true
        );

        Assert.Equal(validRate, item.AdjustedWelfareRate);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(100)]
    public void UpdateAdjustments_WelfareAllowedValues_Succeeds(double validRate)
    {
        var item = PayrollEmployeeItem.Create(
            Guid.NewGuid(),
            "1008",
            "نرگس کارمند",
            baseWelfareAmount: 50000000
        );

        item.UpdateAdjustments(
            adjustedOvertimeRate: 50,
            adjustedWelfareRate: validRate,
            officerNotes: null,
            isExcluded: false,
            isRatedProcess: true
        );

        Assert.Equal(validRate, item.AdjustedWelfareRate);
    }

    [Fact]
    public void ValidateDepartmentLimits_BonusExceedingCap_ThrowsInvalidOperationException()
    {
        // Arrange: Dept with BaseBonusCap of 100,000,000
        var dept = PayrollDepartmentEntry.Create(Guid.NewGuid(), "اداره حسابرسی", baseBonusCap: 100000000);
        var item1 = PayrollEmployeeItem.Create(dept.Id, "201", "کارمند ۱", baseBonusAmount: 60000000);
        var item2 = PayrollEmployeeItem.Create(dept.Id, "202", "کارمند ۲", baseBonusAmount: 50000000);
        dept.Items.Add(item1);
        dept.Items.Add(item2);

        // Unedited items default to 0 and must not trigger cap violation
        dept.ValidateDepartmentLimits("HalfPercentBonus");

        // Explicitly enter bonus amounts exceeding the 100,000,000 cap
        item1.UpdateAdjustments(null, null, null, false, false, adjustedBonusAmount: 60000000);
        item2.UpdateAdjustments(null, null, null, false, false, adjustedBonusAmount: 50000000);

        // Act & Assert: Total = 110,000,000 > 100,000,000 cap
        var ex = Assert.Throws<InvalidOperationException>(() =>
            dept.ValidateDepartmentLimits("HalfPercentBonus"));

        Assert.Contains("مجموع پاداش نیم درصد", ex.Message);
    }

    [Fact]
    public void GetEffectiveAmounts_UneditedItems_DefaultToZero()
    {
        var item = PayrollEmployeeItem.Create(
            Guid.NewGuid(),
            "9001",
            "کارمند پیش‌فرض",
            initialOvertimeRate: 40,
            initialWelfareRate: 60,
            baseOvertimeAmount: 200000,
            baseWelfareAmount: 50000000
        );

        Assert.Equal(0, item.GetEffectiveOvertimeAmount());
        Assert.Equal(0, item.GetEffectiveWelfareAmount());

        item.UpdateAdjustments(10, 20, null, false, isRatedProcess: true);

        Assert.Equal(2000000, item.GetEffectiveOvertimeAmount());
        Assert.Equal(10000000, item.GetEffectiveWelfareAmount());
    }

    [Fact]
    public void TwoTierWorkflow_Submitted_ApproveByDeputy_TransitionsToDeputyApproved()
    {
        // Arrange
        var dept = PayrollDepartmentEntry.Create(Guid.NewGuid(), "اداره فناوری");
        var officerId = Guid.NewGuid();
        var deputyId = Guid.NewGuid();
        var managerId = Guid.NewGuid();

        // 1. Submit
        dept.Submit(officerId, "ارسال به معاونت");
        Assert.Equal(PayrollDepartmentStatus.Submitted, dept.Status);
        Assert.Equal(officerId, dept.SubmittedByUserId);

        // 2. Deputy Approval
        dept.ApproveByDeputy(deputyId);
        Assert.Equal(PayrollDepartmentStatus.DeputyApproved, dept.Status);
        Assert.Equal(deputyId, dept.DeputyApprovedByUserId);
        Assert.NotNull(dept.DeputyApprovedAt);

        // 3. Manager's Office Approval
        dept.Approve(managerId);
        Assert.Equal(PayrollDepartmentStatus.Approved, dept.Status);
        Assert.Equal(managerId, dept.ApprovedByUserId);
        Assert.NotNull(dept.ApprovedAt);
    }

    [Fact]
    public void TwoTierWorkflow_Reject_ResetsApprovalsAndTransitionsToRejected()
    {
        // Arrange
        var dept = PayrollDepartmentEntry.Create(Guid.NewGuid(), "اداره امور مالیاتی");
        dept.Submit(Guid.NewGuid());
        dept.ApproveByDeputy(Guid.NewGuid());

        // Act: Manager returns/rejects for corrections
        dept.Reject("عدم رعایت سقف اضافه کار");

        // Assert
        Assert.Equal(PayrollDepartmentStatus.Rejected, dept.Status);
        Assert.Equal("عدم رعایت سقف اضافه کار", dept.RejectionReason);
        Assert.Null(dept.DeputyApprovedByUserId);
        Assert.Null(dept.DeputyApprovedAt);
        Assert.Null(dept.ApprovedByUserId);
        Assert.Null(dept.ApprovedAt);
    }

    [Fact]
    public void Create_PayrollEmployeeItem_DefaultsCalculatedAmountsToZero()
    {
        var item = PayrollEmployeeItem.Create(
            departmentEntryId: Guid.NewGuid(),
            personnelNumber: "12345",
            employeeName: "تست کارمند",
            initialOvertimeRate: 600000,
            initialWelfareRate: 100000000,
            baseOvertimeAmount: 80,
            baseWelfareAmount: 60,
            calculatedOvertimeAmount: 0,
            calculatedWelfareAmount: 0
        );

        Assert.Equal(0, item.CalculatedOvertimeAmount);
        Assert.Equal(0, item.CalculatedWelfareAmount);
    }

    [Fact]
    public void UpdateAdjustments_WhenExcluded_SetsRatesAndAmountsToZero()
    {
        var item = PayrollEmployeeItem.Create(
            departmentEntryId: Guid.NewGuid(),
            personnelNumber: "12345",
            employeeName: "تست کارمند",
            initialOvertimeRate: 500000,
            initialWelfareRate: 80000000,
            baseOvertimeAmount: 90,
            baseWelfareAmount: 70
        );

        // Act: Exclude employee
        item.UpdateAdjustments(
            adjustedOvertimeRate: 50,
            adjustedWelfareRate: 60,
            officerNotes: "محروم",
            isExcluded: true,
            isRatedProcess: true
        );

        // Assert: Both rates and amounts are zeroed
        Assert.True(item.IsExcluded);
        Assert.Equal(0, item.AdjustedOvertimeRate);
        Assert.Equal(0, item.AdjustedWelfareRate);
        Assert.Equal(0, item.CalculatedOvertimeAmount);
        Assert.Equal(0, item.CalculatedWelfareAmount);
    }

    [Fact]
    public void UpdateAdjustments_NullAdjustedRates_KeepsAmountsZeroUntilCompleted()
    {
        var item = PayrollEmployeeItem.Create(
            departmentEntryId: Guid.NewGuid(),
            personnelNumber: "12345",
            employeeName: "تست کارمند",
            initialOvertimeRate: 500000,
            initialWelfareRate: 80000000,
            baseOvertimeAmount: 90,
            baseWelfareAmount: 70
        );

        // Act: Save draft with null adjusted rates (unadjusted)
        item.UpdateAdjustments(
            adjustedOvertimeRate: null,
            adjustedWelfareRate: null,
            officerNotes: null,
            isExcluded: false,
            isRatedProcess: true
        );

        // Assert: Amounts remain zero until numbers are completed
        Assert.Equal(0, item.CalculatedOvertimeAmount);
        Assert.Equal(0, item.CalculatedWelfareAmount);
    }

    [Fact]
    public void GetEffectiveAmounts_BeforeCompletion_ReturnsBaseCalculatedAmounts()
    {
        var item = PayrollEmployeeItem.Create(
            departmentEntryId: Guid.NewGuid(),
            personnelNumber: "12345",
            employeeName: "تست کارمند",
            initialOvertimeRate: 500000,
            initialWelfareRate: 80000000,
            baseOvertimeAmount: 90,
            baseWelfareAmount: 70
        );

        // Before officer completes row, row amounts are zero
        Assert.Equal(0, item.CalculatedOvertimeAmount);
        Assert.Equal(0, item.CalculatedWelfareAmount);

        // Before officer completes row, effective amounts default to zero
        Assert.Equal(0, item.GetEffectiveOvertimeAmount());
        Assert.Equal(0, item.GetEffectiveWelfareAmount());
    }

    [Fact]
    public void GetEffectiveAmounts_AfterCompletionOrExclusion_ReflectsActualOrZero()
    {
        var item = PayrollEmployeeItem.Create(
            departmentEntryId: Guid.NewGuid(),
            personnelNumber: "12345",
            employeeName: "تست کارمند",
            initialOvertimeRate: 500000,
            initialWelfareRate: 80000000,
            baseOvertimeAmount: 90,
            baseWelfareAmount: 70
        );

        item.UpdateAdjustments(
            adjustedOvertimeRate: 40,
            adjustedWelfareRate: 50,
            officerNotes: null,
            isExcluded: false,
            isRatedProcess: true
        );

        Assert.Equal(20000000, item.GetEffectiveOvertimeAmount()); // 500,000 * 40
        Assert.Equal(40000000, item.GetEffectiveWelfareAmount());  // 80,000,000 * 50%

        // When excluded
        item.UpdateAdjustments(
            adjustedOvertimeRate: 40,
            adjustedWelfareRate: 50,
            officerNotes: null,
            isExcluded: true,
            isRatedProcess: true
        );

        Assert.Equal(0, item.GetEffectiveOvertimeAmount());
        Assert.Equal(0, item.GetEffectiveWelfareAmount());
    }
}
