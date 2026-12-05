using AutoMapper;
using TaxSummary.Application.DTOs;
using TaxSummary.Application.DTOs.Auth;
using TaxSummary.Application.DTOs.Branding;
using TaxSummary.Application.DTOs.Office;
using TaxSummary.Domain.Entities;

namespace TaxSummary.Application.Mapping;

/// <summary>
/// AutoMapper profile for entity-DTO mappings
/// </summary>
public class MappingProfile : Profile
{
    public MappingProfile()
    {
        // Employee mappings
        CreateMap<Employee, EmployeeDto>().MaxDepth(5);
        CreateMap<EmployeeDto, Employee>()
            .MaxDepth(5)
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.CreatedAt, opt => opt.Ignore())
            .ForMember(dest => dest.UpdatedAt, opt => opt.Ignore())
            .ForMember(dest => dest.AdministrativeStatus, opt => opt.Ignore())
            .ForMember(dest => dest.PerformanceCapabilities, opt => opt.Ignore());

        // Administrative Status mappings
        CreateMap<AdministrativeStatus, AdministrativeStatusDto>().MaxDepth(5);
        CreateMap<AdministrativeStatusDto, AdministrativeStatus>()
            .MaxDepth(5)
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.Employee, opt => opt.Ignore())
            .ForMember(dest => dest.CreatedAt, opt => opt.Ignore())
            .ForMember(dest => dest.UpdatedAt, opt => opt.Ignore());

        // Performance Capability mappings
        CreateMap<PerformanceCapability, PerformanceCapabilityDto>().MaxDepth(5);
        CreateMap<PerformanceCapabilityDto, PerformanceCapability>()
            .MaxDepth(5)
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.Employee, opt => opt.Ignore())
            .ForMember(dest => dest.CreatedAt, opt => opt.Ignore())
            .ForMember(dest => dest.UpdatedAt, opt => opt.Ignore());

        CreateMap<CreatePerformanceCapabilityDto, PerformanceCapability>()
            .MaxDepth(5)
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.EmployeeId, opt => opt.Ignore())
            .ForMember(dest => dest.Employee, opt => opt.Ignore())
            .ForMember(dest => dest.CreatedAt, opt => opt.Ignore())
            .ForMember(dest => dest.UpdatedAt, opt => opt.Ignore());

        // Employee Report mappings
        CreateMap<Employee, EmployeeReportDto>()
            .MaxDepth(5)
            .ForMember(dest => dest.Employee, opt => opt.MapFrom(src => src))
            .ForMember(dest => dest.AdminStatus, opt => opt.MapFrom(src => src.AdministrativeStatus))
            .ForMember(dest => dest.Capabilities, opt => opt.MapFrom(src => src.PerformanceCapabilities));

        // Office mappings
        CreateMap<Office, OfficeSummaryDto>();
        CreateMap<Office, OfficeDto>()
            .ForMember(dest => dest.EmployeeCount, opt => opt.MapFrom(src => src.Employees.Count));

        // User mappings
        CreateMap<User, UserDto>()
            .ForMember(dest => dest.AssignedOffices, opt => opt.MapFrom(src => src.UserOffices.Where(uo => uo.Office != null).Select(uo => uo.Office)))
            .ForMember(dest => dest.FirstName, opt => opt.MapFrom(src => src.Employee != null ? src.Employee.FirstName : null))
            .ForMember(dest => dest.LastName, opt => opt.MapFrom(src => src.Employee != null ? src.Employee.LastName : null))
            .ForMember(dest => dest.FullName, opt => opt.MapFrom(src => 
                src.Employee != null && (!string.IsNullOrWhiteSpace(src.Employee.FirstName) || !string.IsNullOrWhiteSpace(src.Employee.LastName))
                    ? $"{src.Employee.FirstName} {src.Employee.LastName}".Trim()
                    : null))
            .MaxDepth(5);
        
        CreateMap<RegisterRequestDto, User>()
            .MaxDepth(5)
            .ForMember(dest => dest.Id, opt => opt.Ignore())
            .ForMember(dest => dest.PasswordHash, opt => opt.Ignore()) // Handled by AuthService
            .ForMember(dest => dest.IsActive, opt => opt.Ignore())
            .ForMember(dest => dest.FailedLoginAttempts, opt => opt.Ignore())
            .ForMember(dest => dest.LockoutEnd, opt => opt.Ignore())
            .ForMember(dest => dest.CreatedAt, opt => opt.Ignore())
            .ForMember(dest => dest.UpdatedAt, opt => opt.Ignore())
            .ForMember(dest => dest.Employee, opt => opt.Ignore())
            .ForMember(dest => dest.RefreshTokens, opt => opt.Ignore());

        // System Settings & Branding mappings
        CreateMap<SystemSetting, SystemSettingsDto>()
            .ForMember(dest => dest.ReportFreshnessPolicy, opt => opt.Ignore());
    }
}
