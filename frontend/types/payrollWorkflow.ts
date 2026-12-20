export interface PayrollWorkflowStepItem {
  id: string
  stepKey: string
  title: string
  description: string
  stepOrder: number
  isEnabled: boolean
  isMandatory: boolean
  allowedRoles: string
  allowedRolesList: string[]
  updatedAt: string
}

export interface UpdatePayrollWorkflowStepDto {
  stepKey: string
  title: string
  description: string
  stepOrder: number
  isEnabled: boolean
  allowedRoles: string
}

export interface UpdatePayrollWorkflowStepsRequest {
  steps: UpdatePayrollWorkflowStepDto[]
}

export interface PayrollWorkflowStepStatus {
  stepKey: string
  title: string
  stepOrder: number
  isEnabled: boolean
  state: 'completed' | 'current' | 'skipped' | 'upcoming'
}
