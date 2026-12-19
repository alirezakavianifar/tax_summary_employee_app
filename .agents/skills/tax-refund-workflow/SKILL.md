---
name: tax-refund-workflow
description: >-
  Operational and architectural guide for the Mechanized Tax Refund System under Articles 242 and 243 of the Direct Taxes Act (ق.م.م). Use whenever creating, modifying, or debugging refund cases, state machine transitions, statutory delay interest (1.5%/month), debt inquiries, or justification reports (گزارش توجیهی).
---

# Tax Refund Workflow (Articles 242 & 243 ق.م.م)

## 1. Statutory Basis & Flow
- **Article 242**: Refund excess paid when final assessed tax is less than taxpayer payments.
- **Article 243**: **1.5%/month (`0.015m`)** statutory delay interest if rejected or unpaid within 3 months.
- Flow: Registration -> Assessment -> Debt Inquiry (سним) -> `RefundCalculationEngine` -> Hierarchical Approvals -> A4 Justification Report & Payment Order.

## 2. 8-Stage State Machine (`RefundWorkflowStep`, `TaxRefundApprovalAction`)
1. `Draft` (پیش‌نویس) -> edit, attach receipts
2. `UnderReview` (در حال بررسی کارشناسی) -> audit & برگ تشخیص
3. `DebtInquiry` (استعلام بدهی سایر منابع) -> record Sanim/enforcement debts
4. `Calculated` (محاسبه مازاد و خسارت) -> run engine, confirm breakdown
5. `JustificationReport` (گزارش توجیهی) -> generate Art. 242/243 report
6. `OfficeHeadApproved` (تایید رئیس امور مالیاتی) -> sign & forward to finance
7. `TreasuryApproved` (تایید امور مالی و خزانه) -> allocate funds & offset
8. `PaymentIssued` (پرداخت و مختومه) -> record IBAN & close

**Invariants**:
- Cannot advance past `UnderReview` without >= 1 allocated `TaxRefundReceipt`.
- `TaxRefundLetter` liabilities (`TotalDiscoveredDebts`) deduct from `GrossSurplus` before `PrincipalTaxRefund`.
- At `OfficeHeadApproved` (Step 6) or higher, the case and linked receipts/assessments are **immutable**.

## 3. Calculation Engine (`RefundCalculationEngine.cs`)
- `TotalPaidAmount = Receipts.Sum(r => r.AmountRials)`
- `TaxableBase = Math.Max(0, Assessment.AssessedIncome - Assessment.Exemptions)`
- `TotalAssessedTax = Assessment.AssessedTax + Assessment.NonWaivablePenalties`
- `SurplusPaid = TotalAssessedTax - Assessment.TimelyPaymentBonus - TotalPaidAmount` (negative = overpayment)
- `GrossSurplus = SurplusPaid < 0 ? Math.Abs(SurplusPaid) : 0`
- `PrincipalTaxRefund = Math.Max(0, GrossSurplus - TotalDiscoveredDebts)`
- `DelayDamages = (DelayMonths > 0 && PrincipalTaxRefund > 0) ? Math.Round(PrincipalTaxRefund * 0.015m * DelayMonths, 0) : 0`
- `GrandTotalRefundable = PrincipalTaxRefund + StampDutyRefund + OtherRefund + PenaltiesRefund + DelayDamages`

## 4. API & Print Requirements
- Backend (`TaxRefundsController.cs`): `GET /api/taxrefunds`, `GET /api/taxrefunds/{id}`, `POST /api/taxrefunds`, `POST /api/taxrefunds/{id}/calculate`, `POST /api/taxrefunds/{id}/transitions`, `GET /api/taxrefunds/{id}/print-justification`.
- Frontend: `taxRefundApi` in `frontend/lib/api/taxRefund.ts`.
- **Justification Report**: Portrait A4 `@media print` with Table A (receipts), Table B (assessed vs paid), Table C (debt clearance), and 3-role signature block.
- **Payment Order**: 26-digit IBAN (`IR...`) in 4-char blocks + Persian words (حروف) & digits (ارقام).
