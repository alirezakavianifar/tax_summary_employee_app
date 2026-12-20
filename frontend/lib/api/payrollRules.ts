import { apiClient } from './client'
import type {
  PayrollValidationRulesDto,
  UpdatePayrollValidationRulesRequest,
} from '@/types/payrollRules'

const BASE_URL = '/payroll-validation-rules'

export const payrollRulesApi = {
  getRules: async (): Promise<PayrollValidationRulesDto> => {
    const response = await apiClient.get<PayrollValidationRulesDto>(BASE_URL)
    return response.data
  },

  updateRules: async (
    payload: UpdatePayrollValidationRulesRequest
  ): Promise<PayrollValidationRulesDto> => {
    const response = await apiClient.put<PayrollValidationRulesDto>(BASE_URL, payload)
    return response.data
  },

  resetToDefaults: async (): Promise<PayrollValidationRulesDto> => {
    const response = await apiClient.post<PayrollValidationRulesDto>(`${BASE_URL}/reset`)
    return response.data
  },
}
