export interface EmployeeDto {
  id: string
  personnelNumber: string
  firstName: string
  lastName: string
  education: string
  serviceUnit: string
  currentPosition: string
  appointmentPosition: string
  previousExperienceYears: number
  employmentDate?: string
  appointmentDate?: string
  serviceMonths?: number
  nationalId?: string
  photoUrl?: string
  statusDescription?: string
  createdAt: string
  updatedAt?: string
}

export interface AdministrativeStatusDto {
  id: string
  employeeId: string
  missionDays: number
  sickLeaveDays: number
  paidLeaveDays: number
  overtimeHours: number
  delayAndAbsenceHours: number
  hourlyLeaveHours: number
  createdAt: string
  updatedAt?: string
}

export interface PerformanceCapabilityDto {
  id: string
  employeeId: string
  systemRole: string
  // Boolean flags (kept for backward compatibility)
  detectionOfTaxIssues: boolean
  detectionOfTaxEvasion: boolean
  companyIdentification: boolean
  valueAddedRecognition: boolean
  referredOrExecuted: boolean
  // NEW: Numerical tracking - تعداد (Quantity) and مبلغ (Amount)
  detectionOfTaxIssues_Quantity: number
  detectionOfTaxIssues_Amount: number
  detectionOfTaxEvasion_Quantity: number
  detectionOfTaxEvasion_Amount: number
  companyIdentification_Quantity: number
  companyIdentification_Amount: number
  valueAddedRecognition_Quantity: number
  valueAddedRecognition_Amount: number
  referredOrExecuted_Quantity: number
  referredOrExecuted_Amount: number
  // Executive Metrics (Heads of Tax Affairs / رؤسای امور)
  collections1404_Amount?: number
  collections1405_Amount?: number
  totalObjections_Quantity?: number
  issuedRulings_Quantity?: number
  issuedRulings_Percentage?: number
  finalizedObjections_Quantity?: number
  finalizedRulings_Percentage?: number
  // Systemic Audit Performance Metrics (1399 & 1403)
  systemicAudit1399_TotalQuantity?: number
  systemicAudit1399_ObjectionQuantity?: number
  systemicAudit1399_ObjectionPercentage?: number
  systemicAudit1399_FinalizedObjectionQuantity?: number
  systemicAudit1399_FinalizedObjectionPercentage?: number
  systemicAudit1403_TotalQuantity?: number
  systemicAudit1403_ObjectionQuantity?: number
  systemicAudit1403_ObjectionPercentage?: number
  systemicAudit1403_FinalizedObjectionQuantity?: number
  systemicAudit1403_FinalizedObjectionPercentage?: number
  createdAt: string
  updatedAt?: string
}

export interface EmployeeReportDto {
  employee: EmployeeDto
  adminStatus?: AdministrativeStatusDto
  capabilities: PerformanceCapabilityDto[]
}

export interface CreateEmployeeReportDto {
  personnelNumber: string
  firstName: string
  lastName: string
  education: string
  serviceUnit: string
  currentPosition: string
  appointmentPosition: string
  previousExperienceYears: number
  employmentDate?: string
  appointmentDate?: string
  serviceMonths?: number
  nationalId?: string
  photoUrl?: string
  statusDescription?: string
  missionDays: number
  sickLeaveDays: number
  paidLeaveDays: number
  overtimeHours: number
  delayAndAbsenceHours: number
  hourlyLeaveHours: number
  capabilities: CreatePerformanceCapabilityDto[]
}

export interface CreatePerformanceCapabilityDto {
  systemRole: string
  // Boolean flags (kept for backward compatibility)
  detectionOfTaxIssues: boolean
  detectionOfTaxEvasion: boolean
  companyIdentification: boolean
  valueAddedRecognition: boolean
  referredOrExecuted: boolean
  // NEW: Numerical tracking - تعداد (Quantity) and مبلغ (Amount)
  detectionOfTaxIssues_Quantity: number
  detectionOfTaxIssues_Amount: number
  detectionOfTaxEvasion_Quantity: number
  detectionOfTaxEvasion_Amount: number
  companyIdentification_Quantity: number
  companyIdentification_Amount: number
  valueAddedRecognition_Quantity: number
  valueAddedRecognition_Amount: number
  referredOrExecuted_Quantity: number
  referredOrExecuted_Amount: number
  // Executive Metrics (Heads of Tax Affairs / رؤسای امور)
  collections1404_Amount?: number
  collections1405_Amount?: number
  totalObjections_Quantity?: number
  issuedRulings_Quantity?: number
  issuedRulings_Percentage?: number
  finalizedObjections_Quantity?: number
  finalizedRulings_Percentage?: number
  // Systemic Audit Performance Metrics (1399 & 1403)
  systemicAudit1399_TotalQuantity?: number
  systemicAudit1399_ObjectionQuantity?: number
  systemicAudit1399_ObjectionPercentage?: number
  systemicAudit1399_FinalizedObjectionQuantity?: number
  systemicAudit1399_FinalizedObjectionPercentage?: number
  systemicAudit1403_TotalQuantity?: number
  systemicAudit1403_ObjectionQuantity?: number
  systemicAudit1403_ObjectionPercentage?: number
  systemicAudit1403_FinalizedObjectionQuantity?: number
  systemicAudit1403_FinalizedObjectionPercentage?: number
}

export interface UpdateEmployeeReportDto {
  firstName: string
  lastName: string
  education: string
  serviceUnit: string
  currentPosition: string
  appointmentPosition: string
  previousExperienceYears: number
  employmentDate?: string
  appointmentDate?: string
  serviceMonths?: number
  nationalId?: string
  photoUrl?: string
  statusDescription?: string
  missionDays: number
  sickLeaveDays: number
  paidLeaveDays: number
  overtimeHours: number
  delayAndAbsenceHours: number
  hourlyLeaveHours: number
  capabilities: CreatePerformanceCapabilityDto[]
}

export interface PaginatedResponse<T> {
  data: T[]
  pagination: {
    pageNumber: number
    pageSize: number
    totalCount: number
    totalPages: number
  }
}

export interface OfficeDto {
  id: string
  code: string
  name: string
  description?: string
  isActive: boolean
  employeeCount: number
  userCount?: number
  refundCaseCount?: number
  auditAssessmentCount?: number
  savedPresetCount?: number
  canonicalKey?: string | null
  isAuditGroup?: boolean
  createdAt: string
}

export interface OfficeSummaryDto {
  id: string
  code: string
  name: string
}
