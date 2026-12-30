using AutoMapper;
using TaxSummary.Application.DTOs.Reporting;
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.ValueObjects.Reporting;

namespace TaxSummary.Application.Mapping;

public class ReportingMappingProfile : Profile
{
    public ReportingMappingProfile()
    {
        CreateMap<ReportDefinition, ReportDefinitionDto>()
            .ForMember(dest => dest.Columns, opt => opt.Ignore())
            .ForMember(dest => dest.SourceKind, opt => opt.Ignore())
            .ForMember(dest => dest.DefaultPivotConfig, opt => opt.Ignore())
            .ForMember(dest => dest.ViewSettings, opt => opt.Ignore())
            .ForMember(dest => dest.ResolvedCapabilities, opt => opt.Ignore())
            .ForMember(dest => dest.Freshness, opt => opt.Ignore())
            .ForMember(dest => dest.IsUnseen, opt => opt.Ignore())
            .ForMember(dest => dest.UnseenStatus, opt => opt.Ignore())
            .ForMember(dest => dest.LastViewedAt, opt => opt.Ignore());

        CreateMap<SavedReportPreset, SavedReportPresetDto>()
            .ForMember(dest => dest.ReportCode, opt => opt.MapFrom(src => src.ReportDefinition != null ? src.ReportDefinition.Code : string.Empty));

        CreateMap<ExecutiveKpiSnapshot, ExecutiveKpiMetricsDto>();

        CreateMap<DepartmentBudgetVariance, TopDepartmentBudgetDto>();

        CreateMap<TaxSourceDistribution, TaxSourceDistributionDto>();
    }
}
