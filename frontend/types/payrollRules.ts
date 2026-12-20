export interface PayrollValidationRulesDto {
  id?: string
  maxOvertimeHoursStandard: number
  maxOvertimeHoursLabor: number
  enableMinOvertimeThreshold: boolean
  minOvertimeHoursThreshold: number
  requireIntegerOvertime: boolean
  maxWelfarePercentage: number
  enableMinWelfareThreshold: boolean
  minWelfarePercentageThreshold: number
  updatedAt?: string
}

export interface UpdatePayrollValidationRulesRequest {
  maxOvertimeHoursStandard: number
  maxOvertimeHoursLabor: number
  enableMinOvertimeThreshold: boolean
  minOvertimeHoursThreshold: number
  requireIntegerOvertime: boolean
  maxWelfarePercentage: number
  enableMinWelfareThreshold: boolean
  minWelfarePercentageThreshold: number
}
