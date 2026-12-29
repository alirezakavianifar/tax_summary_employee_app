import { apiClient } from './client'
import { OfficeDto } from './types'

export interface CreateOfficeRequest {
  code: string
  name: string
  description?: string
}

export interface UpdateOfficeRequest {
  name: string
  description?: string
  isActive: boolean
}

export interface MergeOfficesRequest {
  targetOfficeId: string
  sourceOfficeIds: string[]
}

export interface MergeOfficesResult {
  targetOfficeId: string
  mergedCount: number
  employeesMoved: number
  userOfficesMoved: number
  refundCasesMoved: number
  auditAssessmentsMoved: number
  savedPresetsMoved: number
}

export interface AutoMergeDuplicatesResult {
  mergedCount: number
}

export const officesApi = {
  getAll: async () => {
    const response = await apiClient.get<OfficeDto[]>('/offices')
    return response.data
  },

  getById: async (id: string) => {
    const response = await apiClient.get<OfficeDto>(`/offices/${id}`)
    return response.data
  },

  create: async (data: CreateOfficeRequest) => {
    const response = await apiClient.post<OfficeDto>('/offices', data)
    return response.data
  },

  update: async (id: string, data: UpdateOfficeRequest) => {
    const response = await apiClient.put<OfficeDto>(`/offices/${id}`, data)
    return response.data
  },

  remove: async (id: string) => {
    await apiClient.delete(`/offices/${id}`)
  },

  merge: async (data: MergeOfficesRequest) => {
    const response = await apiClient.post<MergeOfficesResult>('/offices/merge', data)
    return response.data
  },

  autoMergeDuplicates: async () => {
    const response = await apiClient.post<AutoMergeDuplicatesResult>('/offices/auto-merge-duplicates')
    return response.data
  },
}
