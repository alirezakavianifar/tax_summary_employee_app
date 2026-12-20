import { apiClient } from './client'
import type {
  PayrollWorkflowStepItem,
  UpdatePayrollWorkflowStepsRequest,
} from '@/types/payrollWorkflow'

const BASE_URL = '/payroll-workflow-settings'

export const payrollWorkflowApi = {
  getAllSteps: async (): Promise<PayrollWorkflowStepItem[]> => {
    const response = await apiClient.get<PayrollWorkflowStepItem[]>(BASE_URL)
    return response.data
  },

  updateWorkflowSteps: async (
    payload: UpdatePayrollWorkflowStepsRequest
  ): Promise<PayrollWorkflowStepItem[]> => {
    const response = await apiClient.put<PayrollWorkflowStepItem[]>(BASE_URL, payload)
    return response.data
  },

  resetToDefaults: async (): Promise<PayrollWorkflowStepItem[]> => {
    const response = await apiClient.post<PayrollWorkflowStepItem[]>(`${BASE_URL}/reset`)
    return response.data
  },
}
