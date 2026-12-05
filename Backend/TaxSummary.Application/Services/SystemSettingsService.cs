using System.Text.Json;
using AutoMapper;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using TaxSummary.Application.DTOs.Branding;
using TaxSummary.Domain.Common;
using TaxSummary.Domain.Entities;
using TaxSummary.Domain.Interfaces;

namespace TaxSummary.Application.Services;

public class SystemSettingsService : ISystemSettingsService
{
    private readonly ISystemSettingsRepository _repository;
    private readonly IFileStorageService _fileStorageService;
    private readonly IMapper _mapper;
    private readonly IValidator<UpdateSystemSettingsDto> _validator;
    private readonly ILogger<SystemSettingsService> _logger;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions CamelJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly HashSet<string> ValidThemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "blue", "emerald", "purple", "amber", "rose", "cyan", "indigo", "slate"
    };

    private static readonly HashSet<string> ValidEffects = new(StringComparer.OrdinalIgnoreCase)
    {
        "none", "subtle-lift", "shimmer", "glow", "pulse-ring"
    };

    private static readonly HashSet<string> ValidCardStyles = new(StringComparer.OrdinalIgnoreCase)
    {
        "classic", "top-banner", "glass", "elevated", "left-accent"
    };

    private static readonly HashSet<string> ValidDensities = new(StringComparer.OrdinalIgnoreCase)
    {
        "compact", "normal", "comfortable"
    };

    private static readonly HashSet<string> ValidRowHighlights = new(StringComparer.OrdinalIgnoreCase)
    {
        "zebra", "clean", "spotlight"
    };

    private static readonly HashSet<string> ValidBarShapes = new(StringComparer.OrdinalIgnoreCase)
    {
        "rounded", "pill", "underline", "segmented"
    };

    private static readonly HashSet<string> ValidBarFills = new(StringComparer.OrdinalIgnoreCase)
    {
        "solid", "soft", "outline"
    };

    private static readonly HashSet<string> ValidBarLayouts = new(StringComparer.OrdinalIgnoreCase)
    {
        "wrap", "scroll"
    };

    public SystemSettingsService(
        ISystemSettingsRepository repository,
        IFileStorageService fileStorageService,
        IMapper mapper,
        IValidator<UpdateSystemSettingsDto> validator,
        ILogger<SystemSettingsService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _fileStorageService = fileStorageService ?? throw new ArgumentNullException(nameof(fileStorageService));
        _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<Result<SystemSettingsDto>> GetBrandingSettingsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var setting = await _repository.GetOrCreateDefaultAsync(cancellationToken);
            var dto = MapToDto(setting);
            return Result.Success(dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "خطا در دریافت تنظیمات هویت و برندینگ سامانه");
            return Result.Failure<SystemSettingsDto>("خطا در بارگذاری تنظیمات برندینگ سامانه");
        }
    }

    public async Task<Result<SystemSettingsDto>> UpdateBrandingSettingsAsync(
        UpdateSystemSettingsDto request,
        string? updatedBy,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var validationResult = await _validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
            {
                var errors = string.Join(" | ", validationResult.Errors.Select(e => e.ErrorMessage));
                return Result.Failure<SystemSettingsDto>(errors);
            }

            string? sanitizedPolicyJson = null;
            if (!string.IsNullOrWhiteSpace(request.ReportVisualPolicyJson))
            {
                var parsedPolicy = ParseReportVisualPolicy(request.ReportVisualPolicyJson);
                sanitizedPolicyJson = JsonSerializer.Serialize(parsedPolicy, CamelJsonOptions);
            }

            var setting = await _repository.GetOrCreateDefaultAsync(cancellationToken);
            setting.UpdateBranding(
                request.OrganizationName,
                request.SystemTitle,
                request.LogoPath,
                request.ReportingModuleTitle,
                request.ReportingModuleSubtitle,
                request.FooterCopyrightText,
                request.FooterVersionText,
                request.FooterBadgeText,
                request.FooterLinksJson,
                updatedBy,
                request.CollapsedMenuExpandMode,
                request.ShowReportingSubNav,
                request.ReportingCatalogTitle,
                request.ReportingCatalogSubtitle,
                sanitizedPolicyJson);

            await _repository.UpdateAsync(setting, cancellationToken);
            _logger.LogInformation("System branding updated by {UpdatedBy}: Org={OrgName}, Title={Title}",
                updatedBy ?? "Unknown", setting.OrganizationName, setting.SystemTitle);

            var dto = MapToDto(setting);
            return Result.Success(dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "خطا در بروزرسانی تنظیمات برندینگ سامانه");
            return Result.Failure<SystemSettingsDto>("خطا در ذخیره‌سازی تغییرات برندینگ سامانه");
        }
    }

    public async Task<Result<SystemSettingsDto>> UpdateMenuExpandModeAsync(
        string mode,
        string? updatedBy,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var normalizedMode = string.Equals(mode, "hover", StringComparison.OrdinalIgnoreCase) ? "hover" : "click";
            var setting = await _repository.GetOrCreateDefaultAsync(cancellationToken);
            setting.UpdateCollapsedMenuExpandMode(normalizedMode, updatedBy);

            await _repository.UpdateAsync(setting, cancellationToken);
            _logger.LogInformation("Collapsed menu expand mode updated by {UpdatedBy} to {Mode}",
                updatedBy ?? "Unknown", setting.CollapsedMenuExpandMode);

            var dto = MapToDto(setting);
            return Result.Success(dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "خطا در بروزرسانی نحوه باز شدن منوی کناری");
            return Result.Failure<SystemSettingsDto>("خطا در بروزرسانی تنظیمات نحوه باز شدن منوی کناری");
        }
    }

    public async Task<Result<SystemSettingsDto>> UpdateReportingSubNavAsync(
        bool isVisible,
        string? updatedBy,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var setting = await _repository.GetOrCreateDefaultAsync(cancellationToken);
            setting.UpdateReportingSubNavVisibility(isVisible, updatedBy);

            await _repository.UpdateAsync(setting, cancellationToken);
            _logger.LogInformation("Reporting sub-nav visibility updated by {UpdatedBy} to {IsVisible}",
                updatedBy ?? "Unknown", setting.ShowReportingSubNav);

            var dto = MapToDto(setting);
            return Result.Success(dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "خطا در بروزرسانی وضعیت نمایش نوار ناوبری ماژول گزارش‌ها");
            return Result.Failure<SystemSettingsDto>("خطا در بروزرسانی تنظیمات نمایش نوار ناوبری ماژول گزارش‌ها");
        }
    }

    public async Task<Result<SystemSettingsDto>> UpdateReportingCatalogHeaderAsync(
        string title,
        string? subtitle,
        string? updatedBy,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var trimmedTitle = title?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(trimmedTitle))
            {
                return Result.Failure<SystemSettingsDto>("وارد کردن عنوان کاتالوگ گزارش‌ها الزامی است");
            }
            if (trimmedTitle.Length > 250)
            {
                return Result.Failure<SystemSettingsDto>("عنوان کاتالوگ گزارش‌ها نمی‌تواند بیش از ۲۵۰ کاراکتر باشد");
            }

            var trimmedSubtitle = subtitle?.Trim() ?? string.Empty;
            if (trimmedSubtitle.Length > 500)
            {
                return Result.Failure<SystemSettingsDto>("توضیحات کاتالوگ گزارش‌ها نمی‌تواند بیش از ۵۰۰ کاراکتر باشد");
            }

            var setting = await _repository.GetOrCreateDefaultAsync(cancellationToken);
            setting.UpdateReportingCatalogHeader(trimmedTitle, trimmedSubtitle, updatedBy);

            await _repository.UpdateAsync(setting, cancellationToken);
            _logger.LogInformation("Reporting catalog header updated by {UpdatedBy}: Title={Title}",
                updatedBy ?? "Unknown", setting.ReportingCatalogTitle);

            var dto = MapToDto(setting);
            return Result.Success(dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "خطا در بروزرسانی عنوان و توضیحات کاتالوگ گزارش‌ها");
            return Result.Failure<SystemSettingsDto>("خطا در بروزرسانی عنوان و توضیحات کاتالوگ گزارش‌ها");
        }
    }

    public async Task<Result<SystemSettingsDto>> UpdateReportVisualPolicyAsync(
        ReportVisualPolicyDto policy,
        string? updatedBy,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (policy == null)
            {
                return Result.Failure<SystemSettingsDto>("پیکربندی جلوه‌های بصری گزارش‌ها نامعتبر است");
            }

            var sanitized = SanitizeReportVisualPolicy(policy);
            var serialized = JsonSerializer.Serialize(sanitized, CamelJsonOptions);
            if (serialized.Length > 8000)
            {
                return Result.Failure<SystemSettingsDto>("حجم پیکربندی جلوه‌های بصری بیش از حد مجاز است");
            }

            var setting = await _repository.GetOrCreateDefaultAsync(cancellationToken);
            setting.UpdateReportVisualPolicy(serialized, updatedBy);

            await _repository.UpdateAsync(setting, cancellationToken);
            _logger.LogInformation("Report visual policy updated by {UpdatedBy}: MotionMode={MotionMode}, AllowCreator={AllowCreator}",
                updatedBy ?? "Unknown", sanitized.MotionMode, sanitized.AllowCreatorCustomization);

            var dto = MapToDto(setting);
            return Result.Success(dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "خطا در بروزرسانی سیاست جلوه‌های بصری گزارش‌ها");
            return Result.Failure<SystemSettingsDto>("خطا در ذخیره‌سازی تنظیمات جلوه‌های بصری گزارش‌ها");
        }
    }

    public async Task<Result<SystemSettingsDto>> UpdateReportFreshnessPolicyAsync(
        ReportFreshnessPolicyDto policy,
        string? updatedBy,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (policy == null)
            {
                return Result.Failure<SystemSettingsDto>("پیکربندی پایش تازگی گزارش‌ها نامعتبر است");
            }

            var sanitized = SanitizeReportFreshnessPolicy(policy);
            var serialized = JsonSerializer.Serialize(sanitized, CamelJsonOptions);
            if (serialized.Length > 2000)
            {
                return Result.Failure<SystemSettingsDto>("حجم پیکربندی پایش تازگی گزارش‌ها بیش از حد مجاز است");
            }

            var setting = await _repository.GetOrCreateDefaultAsync(cancellationToken);
            setting.UpdateReportFreshnessPolicy(serialized, updatedBy);

            await _repository.UpdateAsync(setting, cancellationToken);
            _logger.LogInformation(
                "Report freshness policy updated by {UpdatedBy}: Enabled={Enabled}, Excel={ExcelDays}d, Sql={SqlDays}d, System={SysDays}d",
                updatedBy ?? "Unknown",
                sanitized.Enabled,
                sanitized.ExcelDefaultIntervalDays,
                sanitized.SqlServerDefaultIntervalDays,
                sanitized.SystemDefaultIntervalDays);

            var dto = MapToDto(setting);
            return Result.Success(dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "خطا در بروزرسانی تنظیمات پایش تازگی گزارش‌ها");
            return Result.Failure<SystemSettingsDto>("خطا در ذخیره‌سازی تنظیمات پایش تازگی گزارش‌ها");
        }
    }

    public async Task<Result<SystemSettingsDto>> UpdateLogoAsync(
        IFormFile logoFile,
        string? updatedBy,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (logoFile == null || logoFile.Length == 0)
                return Result.Failure<SystemSettingsDto>("فایل تصویر لوگو ارسال نشده است");

            var logoUrl = await _fileStorageService.SaveBrandingLogoAsync(logoFile);

            var setting = await _repository.GetOrCreateDefaultAsync(cancellationToken);
            setting.UpdateLogo(logoUrl, updatedBy);

            await _repository.UpdateAsync(setting, cancellationToken);
            _logger.LogInformation("System logo updated by {UpdatedBy}: {LogoUrl}", updatedBy ?? "Unknown", logoUrl);

            var dto = MapToDto(setting);
            return Result.Success(dto);
        }
        catch (ArgumentException aex)
        {
            return Result.Failure<SystemSettingsDto>(aex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "خطا در بارگذاری فایل لوگوی سامانه");
            return Result.Failure<SystemSettingsDto>("خطا در بارگذاری و ذخیره فایل تصویر لوگو");
        }
    }

    public async Task<Result<SystemSettingsDto>> ResetToDefaultsAsync(
        string? updatedBy,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var setting = await _repository.GetOrCreateDefaultAsync(cancellationToken);
            setting.ResetToDefaults(updatedBy);

            await _repository.UpdateAsync(setting, cancellationToken);
            _logger.LogInformation("System branding reset to defaults by {UpdatedBy}", updatedBy ?? "Unknown");

            var dto = MapToDto(setting);
            return Result.Success(dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "خطا در بازنشانی تنظیمات برندینگ به پیش‌فرض");
            return Result.Failure<SystemSettingsDto>("خطا در بازنشانی تنظیمات برندینگ");
        }
    }

    private SystemSettingsDto MapToDto(SystemSetting setting)
    {
        var dto = _mapper.Map<SystemSettingsDto>(setting);
        if (!string.IsNullOrWhiteSpace(setting.FooterLinksJson))
        {
            try
            {
                var links = JsonSerializer.Deserialize<List<FooterLinkDto>>(setting.FooterLinksJson, JsonOptions);
                if (links != null)
                {
                    dto.FooterLinks = links.OrderBy(l => l.Order).ToList();
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to deserialize FooterLinksJson for SystemSetting {Id}", setting.Id);
            }
        }
        dto.ReportVisualPolicy = ParseReportVisualPolicy(setting.ReportVisualPolicyJson);
        dto.ReportVisualPolicyJson = JsonSerializer.Serialize(dto.ReportVisualPolicy, CamelJsonOptions);
        dto.ReportFreshnessPolicy = ParseReportFreshnessPolicy(setting.ReportFreshnessPolicyJson);
        dto.ReportFreshnessPolicyJson = JsonSerializer.Serialize(dto.ReportFreshnessPolicy, CamelJsonOptions);
        return dto;
    }

    public static ReportFreshnessPolicyDto ParseReportFreshnessPolicy(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return SanitizeReportFreshnessPolicy(null);
        }
        try
        {
            var parsed = JsonSerializer.Deserialize<ReportFreshnessPolicyDto>(json, JsonOptions);
            return SanitizeReportFreshnessPolicy(parsed);
        }
        catch
        {
            return SanitizeReportFreshnessPolicy(null);
        }
    }

    public static ReportFreshnessPolicyDto SanitizeReportFreshnessPolicy(ReportFreshnessPolicyDto? raw)
    {
        var src = raw ?? new ReportFreshnessPolicyDto();
        return new ReportFreshnessPolicyDto
        {
            Enabled = src.Enabled,
            ExcelDefaultIntervalDays = Math.Clamp(src.ExcelDefaultIntervalDays, 0, 3650),
            SqlServerDefaultIntervalDays = Math.Clamp(src.SqlServerDefaultIntervalDays, 0, 3650),
            SystemDefaultIntervalDays = Math.Clamp(src.SystemDefaultIntervalDays, 0, 3650),
            WarningLeadDays = Math.Clamp(src.WarningLeadDays, 0, 90),
            TtlWarningLeadDays = Math.Clamp(src.TtlWarningLeadDays, 0, 90)
        };
    }

    public static ReportVisualPolicyDto ParseReportVisualPolicy(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return SanitizeReportVisualPolicy(null);
        }
        try
        {
            var parsed = JsonSerializer.Deserialize<ReportVisualPolicyDto>(json, JsonOptions);
            return SanitizeReportVisualPolicy(parsed);
        }
        catch
        {
            return SanitizeReportVisualPolicy(null);
        }
    }

    public static ReportVisualPolicyDto SanitizeReportVisualPolicy(ReportVisualPolicyDto? raw)
    {
        var source = raw ?? new ReportVisualPolicyDto();
        var motion = (source.MotionMode ?? "full").Trim().ToLowerInvariant();
        if (motion is not ("full" or "subtle" or "minimal"))
        {
            motion = "full";
        }

        var allowedThemes = (source.AllowedThemes ?? new List<string>())
            .Select(t => (t ?? string.Empty).Trim().ToLowerInvariant())
            .Where(t => ValidThemes.Contains(t))
            .Distinct()
            .ToList();
        if (allowedThemes.Count == 0)
        {
            allowedThemes = new List<string> { "blue", "emerald", "purple", "amber", "rose", "cyan", "indigo", "slate" };
        }

        var allowedEffects = (source.AllowedEffects ?? new List<string>())
            .Select(e => (e ?? string.Empty).Trim().ToLowerInvariant())
            .Where(e => ValidEffects.Contains(e))
            .Distinct()
            .ToList();
        if (allowedEffects.Count == 0)
        {
            allowedEffects = new List<string> { "none", "subtle-lift" };
        }

        return new ReportVisualPolicyDto
        {
            MotionMode = motion,
            RespectReducedMotion = source.RespectReducedMotion,
            AllowCreatorCustomization = source.AllowCreatorCustomization,
            AllowPresetCustomization = source.AllowPresetCustomization,
            AllowedThemes = allowedThemes,
            AllowedEffects = allowedEffects,
            EnableTableDataBars = source.EnableTableDataBars,
            EnableSemanticBadges = source.EnableSemanticBadges,
            EnableSkeletonLoading = source.EnableSkeletonLoading,
            EnableLiveBeacons = source.EnableLiveBeacons,
            EnableEntranceAnimation = source.EnableEntranceAnimation,
            SystemDefault = SanitizePresetDefaults(source.SystemDefault, "amber", false),
            ExcelDefault = SanitizePresetDefaults(source.ExcelDefault, "emerald", false),
            SqlServerDefault = SanitizePresetDefaults(source.SqlServerDefault, "blue", true),
            PresetDefault = SanitizePresetDefaults(source.PresetDefault, "amber", false),
            CategoryBar = SanitizeCategoryBar(source.CategoryBar)
        };
    }

    private static ReportCategoryBarConfigDto SanitizeCategoryBar(ReportCategoryBarConfigDto? raw)
    {
        var item = raw ?? new ReportCategoryBarConfigDto();
        var shape = (item.Shape ?? "rounded").Trim().ToLowerInvariant();
        if (!ValidBarShapes.Contains(shape)) shape = "rounded";

        var fillStyle = (item.FillStyle ?? "solid").Trim().ToLowerInvariant();
        if (!ValidBarFills.Contains(fillStyle)) fillStyle = "solid";

        var layout = (item.Layout ?? "wrap").Trim().ToLowerInvariant();
        if (!ValidBarLayouts.Contains(layout)) layout = "wrap";

        var allTheme = (item.AllTabTheme ?? "amber").Trim().ToLowerInvariant();
        if (!ValidThemes.Contains(allTheme)) allTheme = "amber";

        var archivedTheme = (item.ArchivedTabTheme ?? "slate").Trim().ToLowerInvariant();
        if (!ValidThemes.Contains(archivedTheme)) archivedTheme = "slate";

        string? allIcon = null;
        if (!string.IsNullOrWhiteSpace(item.AllTabIcon))
        {
            var candidate = item.AllTabIcon.Trim();
            if (System.Text.RegularExpressions.Regex.IsMatch(candidate, @"^[A-Za-z0-9_-]{1,40}$"))
            {
                allIcon = candidate;
            }
        }

        return new ReportCategoryBarConfigDto
        {
            Shape = shape,
            FillStyle = fillStyle,
            Layout = layout,
            ShowCounts = item.ShowCounts,
            AllTabLabel = string.IsNullOrWhiteSpace(item.AllTabLabel) ? "تمام حوزه‌ها" : item.AllTabLabel.Trim()[..Math.Min(item.AllTabLabel.Trim().Length, 60)],
            AllTabTheme = allTheme,
            AllTabIcon = allIcon,
            ArchivedTabLabel = string.IsNullOrWhiteSpace(item.ArchivedTabLabel) ? "بایگانی / غیرفعال" : item.ArchivedTabLabel.Trim()[..Math.Min(item.ArchivedTabLabel.Trim().Length, 60)],
            ArchivedTabTheme = archivedTheme
        };
    }

    private static ReportVisualPresetDefaultsDto SanitizePresetDefaults(
        ReportVisualPresetDefaultsDto? raw,
        string fallbackTheme,
        bool defaultLiveBeacon)
    {
        var item = raw ?? new ReportVisualPresetDefaultsDto();
        var theme = (item.ColorTheme ?? fallbackTheme).Trim().ToLowerInvariant();
        if (!ValidThemes.Contains(theme)) theme = fallbackTheme;

        var style = (item.CardStyle ?? "classic").Trim().ToLowerInvariant();
        if (!ValidCardStyles.Contains(style)) style = "classic";

        var effect = (item.HoverEffect ?? "subtle-lift").Trim().ToLowerInvariant();
        if (!ValidEffects.Contains(effect)) effect = "subtle-lift";

        var density = (item.TableDensity ?? "normal").Trim().ToLowerInvariant();
        if (!ValidDensities.Contains(density)) density = "normal";

        var highlight = (item.RowHighlightMode ?? "zebra").Trim().ToLowerInvariant();
        if (!ValidRowHighlights.Contains(highlight)) highlight = "zebra";

        return new ReportVisualPresetDefaultsDto
        {
            ColorTheme = theme,
            CardStyle = style,
            HoverEffect = effect,
            IconName = string.IsNullOrWhiteSpace(item.IconName) ? null : item.IconName.Trim()[..Math.Min(item.IconName.Trim().Length, 40)],
            ShowLiveBeacon = item.ShowLiveBeacon ?? (defaultLiveBeacon ? true : null),
            TableDensity = density,
            ShowDataBars = item.ShowDataBars,
            SemanticBadges = item.SemanticBadges,
            RowHighlightMode = highlight
        };
    }
}
