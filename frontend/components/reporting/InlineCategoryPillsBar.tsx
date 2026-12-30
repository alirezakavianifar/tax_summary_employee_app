'use client'

import React, { useEffect, useMemo, useState } from 'react'
import {
  AlertTriangle,
  Archive,
  BellRing,
  Check,
  ChevronLeft,
  ChevronRight,
  Eye,
  EyeOff,
  Loader2,
  Palette,
  Pencil,
  Plus,
  RotateCcw,
  Trash2,
  X,
} from 'lucide-react'
import { reportCategoriesApi, ReportCategoryItem } from '@/lib/api/reportCategories'
import { useBranding } from '@/contexts/BrandingContext'
import { toPersianDigits } from '@/lib/jalali'
import { MENU_ICON_OPTIONS, resolveMenuIcon } from '@/lib/icons/menuIcons'
import {
  DEFAULT_CATEGORY_BAR_CONFIG,
  REPORT_THEME_PALETTES,
  resolveCategoryPillClasses,
  resolveCategoryPillPalette,
} from '@/lib/constants/reportVisuals'
import type { ReportCategoryBarConfig } from '@/types/systemSettings'

interface InlineCategoryPillsBarProps {
  categories: ReportCategoryItem[]
  selectedSource: number | undefined
  onSelectSource: (source: number | undefined) => void
  isAdmin: boolean
  totalActiveCount: number
  inactiveCount: number
  needsUpdateCount?: number
  unseenCount?: number
  draggingReportCode: string | null
  onDropReportToCategory: (reportCode: string, targetCategoryId: number) => Promise<void>
  onCategoriesChanged: () => Promise<void>
}

const PILL_ICON_CHOICES = MENU_ICON_OPTIONS.filter((opt) =>
  [
    'FileSpreadsheet',
    'Folder',
    'Layers',
    'BarChart3',
    'TrendingUp',
    'Coins',
    'Scale',
    'Building2',
    'Users',
    'ShieldCheck',
    'BookmarkCheck',
    'Briefcase',
    'ClipboardList',
    'UploadCloud',
    'LayoutGrid',
  ].includes(opt.name)
)

type ActiveInlinePanel =
  | { type: 'none' }
  | { type: 'add' }
  | { type: 'style' }
  | { type: 'edit-all' }
  | { type: 'edit-archived' }
  | { type: 'edit-cat'; category: ReportCategoryItem }
  | { type: 'delete-cat'; category: ReportCategoryItem }

export function InlineCategoryPillsBar({
  categories,
  selectedSource,
  onSelectSource,
  isAdmin,
  totalActiveCount,
  inactiveCount,
  needsUpdateCount = 0,
  unseenCount = 0,
  draggingReportCode,
  onDropReportToCategory,
  onCategoriesChanged,
}: InlineCategoryPillsBarProps) {
  const { reportVisualPolicy, updateReportVisualPolicy } = useBranding()
  const barConfig: ReportCategoryBarConfig = {
    ...DEFAULT_CATEGORY_BAR_CONFIG,
    ...(reportVisualPolicy.categoryBar || {}),
  }

  const [isEditMode, setIsEditMode] = useState(false)
  const [managementCategories, setManagementCategories] = useState<ReportCategoryItem[] | null>(null)
  const [loadingManagement, setLoadingManagement] = useState(false)
  const [activePanel, setActivePanel] = useState<ActiveInlinePanel>({ type: 'none' })
  const [dropTargetCatId, setDropTargetCatId] = useState<number | null>(null)
  const [draggingPillId, setDraggingPillId] = useState<number | null>(null)
  const [dragOverPillId, setDragOverPillId] = useState<number | null>(null)
  const [busy, setBusy] = useState(false)
  const [feedbackError, setFeedbackError] = useState<string | null>(null)

  // Shared draft fields for inline Add / Edit panels
  const [draftCode, setDraftCode] = useState('')
  const [draftTitle, setDraftTitle] = useState('')
  const [draftDescription, setDraftDescription] = useState('')
  const [draftColor, setDraftColor] = useState<string>('amber')
  const [draftIcon, setDraftIcon] = useState<string | null>(null)
  const [draftIsActive, setDraftIsActive] = useState(true)
  const [reassignTargetId, setReassignTargetId] = useState<number | ''>('')

  // Bar style draft
  const [styleDraft, setStyleDraft] = useState<ReportCategoryBarConfig>(barConfig)

  useEffect(() => {
    setStyleDraft({
      ...DEFAULT_CATEGORY_BAR_CONFIG,
      ...(reportVisualPolicy.categoryBar || {}),
    })
  }, [reportVisualPolicy.categoryBar])

  const loadManagementCategories = async () => {
    if (!isAdmin) return
    try {
      setLoadingManagement(true)
      const list = await reportCategoriesApi.getAllForManagement()
      setManagementCategories(list || [])
    } catch {
      // Fallback to active categories
    } finally {
      setLoadingManagement(false)
    }
  }

  useEffect(() => {
    if (isEditMode && isAdmin) {
      loadManagementCategories()
    } else {
      setActivePanel({ type: 'none' })
      setFeedbackError(null)
    }
  }, [isEditMode, isAdmin])

  const displayedCategories = useMemo(() => {
    if (isEditMode && managementCategories) {
      const freshById = new Map(categories.map((c) => [c.id, c]))
      return managementCategories
        .map((mc) => {
          const fresh = freshById.get(mc.id)
          return fresh ? { ...mc, reportCount: fresh.reportCount } : mc
        })
        .sort((a, b) => a.displayOrder - b.displayOrder || a.id - b.id)
    }
    return [...categories].sort((a, b) => a.displayOrder - b.displayOrder || a.id - b.id)
  }, [isEditMode, managementCategories, categories])

  const openAddPanel = () => {
    setFeedbackError(null)
    setDraftTitle('')
    setDraftCode(`CAT_${Math.floor(100 + Math.random() * 900)}`)
    setDraftDescription('')
    setDraftColor('blue')
    setDraftIcon('Folder')
    setActivePanel({ type: 'add' })
  }

  const openEditCategoryPanel = (cat: ReportCategoryItem) => {
    setFeedbackError(null)
    setDraftTitle(cat.title)
    setDraftDescription(cat.description || '')
    setDraftColor(cat.colorTheme || 'amber')
    setDraftIcon(cat.iconName || null)
    setDraftIsActive(cat.isActive)
    setActivePanel({ type: 'edit-cat', category: cat })
  }

  const openEditAllTab = () => {
    setFeedbackError(null)
    setDraftTitle(barConfig.allTabLabel || 'تمام حوزه‌ها')
    setDraftColor(barConfig.allTabTheme || 'amber')
    setDraftIcon(barConfig.allTabIcon || null)
    setActivePanel({ type: 'edit-all' })
  }

  const openEditArchivedTab = () => {
    setFeedbackError(null)
    setDraftTitle(barConfig.archivedTabLabel || 'بایگانی / غیرفعال')
    setDraftColor(barConfig.archivedTabTheme || 'slate')
    setActivePanel({ type: 'edit-archived' })
  }

  const openDeleteCategoryPanel = (cat: ReportCategoryItem) => {
    setFeedbackError(null)
    const fallbackTarget = displayedCategories.find((c) => c.id !== cat.id && c.isActive)?.id ?? ''
    setReassignTargetId(fallbackTarget)
    setActivePanel({ type: 'delete-cat', category: cat })
  }

  const handleSaveBarStyle = async (nextConfig: ReportCategoryBarConfig) => {
    try {
      setBusy(true)
      setFeedbackError(null)
      await updateReportVisualPolicy({
        ...reportVisualPolicy,
        categoryBar: nextConfig,
      })
      setStyleDraft(nextConfig)
      setActivePanel({ type: 'none' })
    } catch (err: any) {
      setFeedbackError(err?.message || 'خطا در ذخیره استایل نوار دسته‌بندی‌ها')
    } finally {
      setBusy(false)
    }
  }

  const handleCreateSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!draftTitle.trim()) {
      setFeedbackError('وارد کردن عنوان دسته‌بندی الزامی است.')
      return
    }
    const cleanCode = draftCode.trim().toUpperCase().replace(/[^A-Z0-9_]/g, '_')
    if (!cleanCode || cleanCode.length < 2) {
      setFeedbackError('کد انگلیسی دسته‌بندی باید حداقل ۲ کاراکتر لاتین یا رقم باشد.')
      return
    }

    try {
      setBusy(true)
      setFeedbackError(null)
      const maxOrder = displayedCategories.reduce((m, c) => Math.max(m, c.displayOrder), 0)
      await reportCategoriesApi.create({
        code: cleanCode,
        title: draftTitle.trim(),
        description: draftDescription.trim() || undefined,
        displayOrder: maxOrder + 10,
        colorTheme: draftColor,
        iconName: draftIcon,
      })
      await Promise.all([onCategoriesChanged(), loadManagementCategories()])
      setActivePanel({ type: 'none' })
    } catch (err: any) {
      setFeedbackError(err?.response?.data?.error || err?.message || 'خطا در ایجاد دسته‌بندی جدید')
    } finally {
      setBusy(false)
    }
  }

  const handleEditCategorySubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (activePanel.type !== 'edit-cat') return
    if (!draftTitle.trim()) {
      setFeedbackError('عنوان دسته‌بندی نمی‌تواند خالی باشد.')
      return
    }

    try {
      setBusy(true)
      setFeedbackError(null)
      const cat = activePanel.category
      await reportCategoriesApi.update(cat.id, {
        title: draftTitle.trim(),
        description: draftDescription.trim() || undefined,
        displayOrder: cat.displayOrder,
        isActive: draftIsActive,
        colorTheme: draftColor,
        iconName: draftIcon,
      })
      await Promise.all([onCategoriesChanged(), loadManagementCategories()])
      setActivePanel({ type: 'none' })
    } catch (err: any) {
      setFeedbackError(err?.response?.data?.error || err?.message || 'خطا در ویرایش دسته‌بندی')
    } finally {
      setBusy(false)
    }
  }

  const handleEditSpecialTabSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (activePanel.type !== 'edit-all' && activePanel.type !== 'edit-archived') return
    const nextConfig: ReportCategoryBarConfig =
      activePanel.type === 'edit-all'
        ? {
            ...barConfig,
            allTabLabel: draftTitle.trim() || 'تمام حوزه‌ها',
            allTabTheme: draftColor,
            allTabIcon: draftIcon,
          }
        : {
            ...barConfig,
            archivedTabLabel: draftTitle.trim() || 'بایگانی / غیرفعال',
            archivedTabTheme: draftColor,
          }
    await handleSaveBarStyle(nextConfig)
  }

  const handleToggleActive = async (cat: ReportCategoryItem) => {
    try {
      setBusy(true)
      setFeedbackError(null)
      await reportCategoriesApi.toggleStatus(cat.id)
      if (!cat.isActive === false && selectedSource === cat.id) {
        onSelectSource(undefined)
      }
      await Promise.all([onCategoriesChanged(), loadManagementCategories()])
    } catch (err: any) {
      setFeedbackError(err?.response?.data?.error || err?.message || 'خطا در تغییر وضعیت نمایش زبانه')
    } finally {
      setBusy(false)
    }
  }

  const handleDeleteConfirm = async (cat: ReportCategoryItem, reassignId?: number) => {
    try {
      setBusy(true)
      setFeedbackError(null)
      await reportCategoriesApi.delete(cat.id, reassignId)
      if (selectedSource === cat.id) {
        onSelectSource(undefined)
      }
      await Promise.all([onCategoriesChanged(), loadManagementCategories()])
      setActivePanel({ type: 'none' })
    } catch (err: any) {
      setFeedbackError(err?.response?.data?.error || err?.message || 'خطا در حذف دسته‌بندی')
    } finally {
      setBusy(false)
    }
  }

  const handleMoveCategory = async (catId: number, direction: 'prev' | 'next') => {
    const idx = displayedCategories.findIndex((c) => c.id === catId)
    const targetIdx = direction === 'prev' ? idx - 1 : idx + 1
    if (idx < 0 || targetIdx < 0 || targetIdx >= displayedCategories.length) return

    const reordered = [...displayedCategories]
    const [moved] = reordered.splice(idx, 1)
    reordered.splice(targetIdx, 0, moved)

    const items = reordered.map((c, i) => ({ id: c.id, displayOrder: (i + 1) * 10 }))
    try {
      setBusy(true)
      setFeedbackError(null)
      const updated = await reportCategoriesApi.reorder(items)
      setManagementCategories(updated)
      await onCategoriesChanged()
    } catch (err: any) {
      setFeedbackError(err?.response?.data?.error || err?.message || 'خطا در تغییر ترتیب زبانه‌ها')
    } finally {
      setBusy(false)
    }
  }

  const handlePillDropReorder = async (sourceId: number, targetId: number) => {
    if (sourceId === targetId) return
    const fromIdx = displayedCategories.findIndex((c) => c.id === sourceId)
    const toIdx = displayedCategories.findIndex((c) => c.id === targetId)
    if (fromIdx < 0 || toIdx < 0) return

    const reordered = [...displayedCategories]
    const [moved] = reordered.splice(fromIdx, 1)
    reordered.splice(toIdx, 0, moved)

    const items = reordered.map((c, i) => ({ id: c.id, displayOrder: (i + 1) * 10 }))
    try {
      setBusy(true)
      setFeedbackError(null)
      const updated = await reportCategoriesApi.reorder(items)
      setManagementCategories(updated)
      await onCategoriesChanged()
    } catch (err: any) {
      setFeedbackError(err?.response?.data?.error || err?.message || 'خطا در تغییر ترتیب زبانه‌ها')
    } finally {
      setBusy(false)
    }
  }

  const containerClass = isEditMode
    ? 'flex flex-wrap items-center gap-2 text-xs'
    : barConfig.shape === 'segmented'
    ? 'flex flex-nowrap items-center gap-1 p-1 bg-slate-100/90 rounded-xl border border-slate-200/80 text-xs overflow-x-auto whitespace-nowrap'
    : 'flex flex-nowrap items-center gap-1.5 overflow-x-auto pb-1 text-xs whitespace-nowrap'

  const allTabIconComp = barConfig.allTabIcon ? resolveMenuIcon(barConfig.allTabIcon) : null
  const AllTabIcon = allTabIconComp

  return (
    <div className="space-y-2.5" dir="rtl">
      {/* Drag-to-category guidance banner when dragging a report card (floating to avoid layout shift) */}
      {isAdmin && draggingReportCode && (
        <div className="pointer-events-none fixed bottom-6 left-1/2 -translate-x-1/2 z-50 px-4 py-2.5 rounded-xl bg-indigo-600 text-white border border-indigo-500 shadow-xl text-xs font-bold flex items-center gap-2 animate-in fade-in duration-150">
          <span>
            کارت گزارش <span className="font-mono">{draggingReportCode}</span> را روی هر یک از دسته‌بندی‌های بالا رها کنید تا به آن حوزه منتقل شود.
          </span>
        </div>
      )}

      {/* Pills Row */}
      <div className={containerClass}>
        {/* 1. "All Domains" Pill */}
        <div className="inline-flex items-center gap-1 shrink-0">
          <button
            type="button"
            onClick={() => onSelectSource(undefined)}
            className={`inline-flex items-center gap-1.5 px-4 py-2 font-bold transition-all whitespace-nowrap cursor-pointer ${resolveCategoryPillClasses(
              {
                themeKey: barConfig.allTabTheme || 'amber',
                shape: barConfig.shape,
                fillStyle: barConfig.fillStyle,
                isSelected: selectedSource === undefined,
              }
            )}`}
          >
            {AllTabIcon && <AllTabIcon className="w-3.5 h-3.5 shrink-0" />}
            <span>{barConfig.allTabLabel || 'تمام حوزه‌ها'}</span>
            {barConfig.showCounts && (
              <span className="text-[10px] font-mono opacity-80">
                ({toPersianDigits(totalActiveCount)})
              </span>
            )}
          </button>

          {isEditMode && isAdmin && (
            <button
              type="button"
              onClick={openEditAllTab}
              title="ویرایش عنوان و رنگ زبانه «تمام حوزه‌ها»"
              className="p-1.5 rounded-lg bg-white border border-slate-200 text-slate-500 hover:text-amber-700 hover:border-amber-300 transition-colors cursor-pointer"
            >
              <Pencil className="w-3 h-3" />
            </button>
          )}
        </div>

        {/* 2. Dynamic Report Category Pills */}
        {displayedCategories.map((cat, idx) => {
          const isSelected = selectedSource === cat.id
          const isDropTarget = dropTargetCatId === cat.id
          const isPillDragOver = dragOverPillId === cat.id
          const CatIcon = cat.iconName ? resolveMenuIcon(cat.iconName) : null
          const canDropReportHere = Boolean(draggingReportCode && cat.isActive)

          return (
            <div
              key={cat.id}
              draggable={isEditMode && isAdmin}
              onDragStart={(e) => {
                if (!isEditMode || !isAdmin || draggingReportCode) return
                setDraggingPillId(cat.id)
                e.dataTransfer.effectAllowed = 'move'
                e.dataTransfer.setData('application/x-category-id', String(cat.id))
              }}
              onDragEnd={() => {
                setDraggingPillId(null)
                setDragOverPillId(null)
              }}
              onDragOver={(e) => {
                if (
                  canDropReportHere ||
                  (isAdmin && cat.isActive && !draggingPillId && e.dataTransfer.types.includes('text/plain'))
                ) {
                  e.preventDefault()
                  e.dataTransfer.dropEffect = 'move'
                  if (dropTargetCatId !== cat.id) setDropTargetCatId(cat.id)
                } else if (isEditMode && draggingPillId && draggingPillId !== cat.id) {
                  e.preventDefault()
                  e.dataTransfer.dropEffect = 'move'
                  if (dragOverPillId !== cat.id) setDragOverPillId(cat.id)
                }
              }}
              onDragLeave={() => {
                if (dropTargetCatId === cat.id) setDropTargetCatId(null)
                if (dragOverPillId === cat.id) setDragOverPillId(null)
              }}
              onDrop={async (e) => {
                const droppedReportCode =
                  draggingReportCode ||
                  (isAdmin && cat.isActive && !draggingPillId && !e.dataTransfer.types.includes('application/x-category-id')
                    ? e.dataTransfer.getData('text/plain')
                    : '')
                if (droppedReportCode && cat.isActive) {
                  e.preventDefault()
                  setDropTargetCatId(null)
                  await onDropReportToCategory(droppedReportCode, cat.id)
                  return
                }
                if (isEditMode && draggingPillId && draggingPillId !== cat.id) {
                  e.preventDefault()
                  const src = draggingPillId
                  setDraggingPillId(null)
                  setDragOverPillId(null)
                  await handlePillDropReorder(src, cat.id)
                }
              }}
              className={`inline-flex items-center gap-1 shrink-0 transition-transform ${
                isPillDragOver ? 'ring-2 ring-indigo-500 rounded-xl scale-[1.03]' : ''
              }`}
            >
              <button
                type="button"
                onClick={() => onSelectSource(cat.id)}
                title={cat.description || undefined}
                className={`inline-flex items-center gap-1.5 px-4 py-2 font-bold transition-all whitespace-nowrap cursor-pointer ${resolveCategoryPillClasses(
                  {
                    themeKey: cat.colorTheme || 'amber',
                    shape: barConfig.shape,
                    fillStyle: barConfig.fillStyle,
                    isSelected,
                    isDropTarget,
                    isInactive: !cat.isActive,
                  }
                )}`}
              >
                {CatIcon && (
                  <CatIcon className="w-3.5 h-3.5 shrink-0 opacity-85" />
                )}
                <span>{cat.title}</span>
                {barConfig.showCounts && (
                  <span className="text-[10px] font-mono opacity-80">
                    ({toPersianDigits(cat.reportCount ?? 0)})
                  </span>
                )}
              </button>

              {isEditMode && isAdmin && (
                <div className="inline-flex items-center gap-0.5 bg-white border border-slate-200 rounded-lg p-0.5 shadow-2xs">
                  <button
                    type="button"
                    disabled={busy || idx === 0}
                    onClick={() => handleMoveCategory(cat.id, 'prev')}
                    title="انتقال به راست (اولویت بالاتر)"
                    className="p-1 rounded text-slate-400 hover:text-slate-800 hover:bg-slate-100 disabled:opacity-30 cursor-pointer"
                  >
                    <ChevronRight className="w-3 h-3" />
                  </button>
                  <button
                    type="button"
                    disabled={busy || idx === displayedCategories.length - 1}
                    onClick={() => handleMoveCategory(cat.id, 'next')}
                    title="انتقال به چپ (اولویت پایین‌تر)"
                    className="p-1 rounded text-slate-400 hover:text-slate-800 hover:bg-slate-100 disabled:opacity-30 cursor-pointer"
                  >
                    <ChevronLeft className="w-3 h-3" />
                  </button>
                  <button
                    type="button"
                    disabled={busy}
                    onClick={() => openEditCategoryPanel(cat)}
                    title="ویرایش عنوان، رنگ و آیکون"
                    className="p-1 rounded text-slate-500 hover:text-amber-700 hover:bg-amber-50 cursor-pointer"
                  >
                    <Pencil className="w-3 h-3" />
                  </button>
                  <button
                    type="button"
                    disabled={busy}
                    onClick={() => handleToggleActive(cat)}
                    title={cat.isActive ? 'مخفی‌سازی موقت از کاربران' : 'فعال‌سازی مجدد'}
                    className="p-1 rounded text-slate-500 hover:text-indigo-700 hover:bg-indigo-50 cursor-pointer"
                  >
                    {cat.isActive ? <EyeOff className="w-3 h-3" /> : <Eye className="w-3 h-3 text-emerald-600" />}
                  </button>
                  {!cat.isSystem && (
                    <button
                      type="button"
                      disabled={busy}
                      onClick={() => openDeleteCategoryPanel(cat)}
                      title="حذف دسته‌بندی"
                      className="p-1 rounded text-rose-500 hover:text-rose-700 hover:bg-rose-50 cursor-pointer"
                    >
                      <Trash2 className="w-3 h-3" />
                    </button>
                  )}
                </div>
              )}
            </div>
          )
        })}

        {/* 3. Admin-only Needs Update & Archived/Inactive Pills */}
        {(unseenCount > 0 || selectedSource === -3) && (
          <button
            type="button"
            title="گزارش‌های دیده‌نشده و بروزرسانی‌های جدید"
            onClick={() => onSelectSource(selectedSource === -3 ? undefined : -3)}
            className={`inline-flex items-center gap-1.5 px-4 py-2 font-bold transition-all whitespace-nowrap shrink-0 cursor-pointer ${resolveCategoryPillClasses(
              {
                themeKey: 'indigo',
                shape: barConfig.shape,
                fillStyle: barConfig.fillStyle,
                isSelected: selectedSource === -3,
              }
            )}`}
          >
            <span
              className={`w-2 h-2 rounded-full shrink-0 ${
                selectedSource === -3 ? 'bg-white' : 'bg-indigo-500 animate-pulse'
              }`}
            />
            <span>دیده‌نشده ({toPersianDigits(unseenCount)})</span>
          </button>
        )}

        {isAdmin && (
          <button
            type="button"
            onClick={() => onSelectSource(-2)}
            className={`inline-flex items-center gap-1.5 px-4 py-2 font-bold transition-all whitespace-nowrap shrink-0 cursor-pointer ${resolveCategoryPillClasses(
              {
                themeKey: needsUpdateCount > 0 ? 'rose' : 'amber',
                shape: barConfig.shape,
                fillStyle: barConfig.fillStyle,
                isSelected: selectedSource === -2,
              }
            )}`}
          >
            <BellRing className={`w-3.5 h-3.5 shrink-0 ${needsUpdateCount > 0 ? 'animate-pulse' : ''}`} />
            <span>
              نیازمند بروزرسانی ({toPersianDigits(needsUpdateCount)})
            </span>
          </button>
        )}

        {isAdmin && (
          <div className="inline-flex items-center gap-1 shrink-0">
            <button
              type="button"
              onClick={() => onSelectSource(-1)}
              className={`inline-flex items-center gap-1.5 px-4 py-2 font-bold transition-all whitespace-nowrap cursor-pointer ${resolveCategoryPillClasses(
                {
                  themeKey: barConfig.archivedTabTheme || 'slate',
                  shape: barConfig.shape,
                  fillStyle: barConfig.fillStyle,
                  isSelected: selectedSource === -1,
                }
              )}`}
            >
              <Archive className="w-3.5 h-3.5 shrink-0" />
              <span>
                {barConfig.archivedTabLabel || 'بایگانی / غیرفعال'} ({toPersianDigits(inactiveCount)})
              </span>
            </button>

            {isEditMode && (
              <button
                type="button"
                onClick={openEditArchivedTab}
                title="ویرایش عنوان و رنگ زبانه «بایگانی / غیرفعال»"
                className="p-1.5 rounded-lg bg-white border border-slate-200 text-slate-500 hover:text-amber-700 hover:border-amber-300 transition-colors cursor-pointer"
              >
                <Pencil className="w-3 h-3" />
              </button>
            )}
          </div>
        )}

        {/* 4. Admin In-Place Controls */}
        {isAdmin && (
          <div className="inline-flex items-center gap-1.5 shrink-0 ms-auto">
            {isEditMode && (
              <>
                <button
                  type="button"
                  onClick={openAddPanel}
                  className="inline-flex items-center gap-1 px-3 py-2 rounded-xl text-xs font-bold bg-emerald-600 hover:bg-emerald-700 text-white shadow-xs transition-colors cursor-pointer"
                >
                  <Plus className="w-3.5 h-3.5" />
                  <span>افزودن حوزه</span>
                </button>

                <button
                  type="button"
                  onClick={() => {
                    setFeedbackError(null)
                    setActivePanel(activePanel.type === 'style' ? { type: 'none' } : { type: 'style' })
                  }}
                  className={`inline-flex items-center gap-1 px-3 py-2 rounded-xl text-xs font-bold border transition-colors cursor-pointer ${
                    activePanel.type === 'style'
                      ? 'bg-indigo-600 text-white border-indigo-600'
                      : 'bg-white text-indigo-700 border-indigo-200 hover:bg-indigo-50'
                  }`}
                >
                  <Palette className="w-3.5 h-3.5" />
                  <span>استایل نوار</span>
                </button>
              </>
            )}

            <button
              type="button"
              onClick={() => setIsEditMode((prev) => !prev)}
              aria-expanded={isEditMode}
              title="ویرایش عنوان، رنگ، ترتیب، افزودن و حذف زبانه‌ها در همین محل"
              className={`inline-flex items-center gap-1.5 px-3 py-2 rounded-xl text-xs font-bold border transition-colors cursor-pointer ${
                isEditMode
                  ? 'bg-slate-900 text-white border-slate-900 shadow-xs'
                  : 'bg-white text-slate-600 border-slate-200 hover:bg-amber-50 hover:text-amber-800 hover:border-amber-300'
              }`}
            >
              {loadingManagement ? (
                <Loader2 className="w-3.5 h-3.5 animate-spin" />
              ) : isEditMode ? (
                <Check className="w-3.5 h-3.5" />
              ) : (
                <Pencil className="w-3.5 h-3.5" />
              )}
              <span>{isEditMode ? 'پایان ویرایش زبانه‌ها' : 'ویرایش زبانه‌ها'}</span>
            </button>
          </div>
        )}
      </div>

      {/* Inline Feedback Error */}
      {feedbackError && (
        <div className="p-3 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-xs font-bold flex items-center justify-between gap-2">
          <div className="flex items-center gap-2">
            <AlertTriangle className="w-4 h-4 shrink-0" />
            <span>{feedbackError}</span>
          </div>
          <button
            type="button"
            onClick={() => setFeedbackError(null)}
            className="p-1 rounded hover:bg-rose-100 cursor-pointer"
          >
            <X className="w-3.5 h-3.5" />
          </button>
        </div>
      )}

      {/* Inline Panel: Add or Edit Category / Special Tab */}
      {(activePanel.type === 'add' ||
        activePanel.type === 'edit-cat' ||
        activePanel.type === 'edit-all' ||
        activePanel.type === 'edit-archived') && (
        <form
          onSubmit={
            activePanel.type === 'add'
              ? handleCreateSubmit
              : activePanel.type === 'edit-cat'
              ? handleEditCategorySubmit
              : handleEditSpecialTabSubmit
          }
          className="bg-white rounded-2xl border border-amber-200 shadow-sm p-4 space-y-3.5 animate-in fade-in duration-150"
        >
          <div className="flex items-center justify-between border-b border-slate-100 pb-2.5">
            <div className="text-xs font-extrabold text-slate-800 flex items-center gap-2">
              {activePanel.type === 'add' ? (
                <>
                  <Plus className="w-4 h-4 text-emerald-600" />
                  <span>افزودن حوزه و زبانه جدید به کاتالوگ گزارش‌ها</span>
                </>
              ) : activePanel.type === 'edit-cat' ? (
                <>
                  <Pencil className="w-4 h-4 text-amber-600" />
                  <span>ویرایش زبانه «{activePanel.category.title}»</span>
                </>
              ) : (
                <>
                  <Pencil className="w-4 h-4 text-amber-600" />
                  <span>ویرایش متن و رنگ زبانه</span>
                </>
              )}
            </div>
            <button
              type="button"
              onClick={() => setActivePanel({ type: 'none' })}
              className="p-1 rounded-lg text-slate-400 hover:text-slate-700 hover:bg-slate-100 cursor-pointer"
            >
              <X className="w-4 h-4" />
            </button>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
            <div>
              <label className="block text-[11px] font-bold text-slate-700 mb-1">
                عنوان نمایشی زبانه *
              </label>
              <input
                type="text"
                value={draftTitle}
                onChange={(e) => setDraftTitle(e.target.value)}
                placeholder="مثلاً: گزارش‌های ویژه مدیریتی"
                autoFocus
                className="w-full px-3 py-2 rounded-xl border border-slate-300 text-xs font-bold text-slate-800 focus:outline-none focus:border-amber-500"
              />
            </div>

            {activePanel.type === 'add' && (
              <div>
                <label className="block text-[11px] font-bold text-slate-700 mb-1">
                  کد سیستمی انگلیسی *
                </label>
                <input
                  type="text"
                  value={draftCode}
                  onChange={(e) => setDraftCode(e.target.value.toUpperCase())}
                  dir="ltr"
                  placeholder="SPECIAL_REPORTS"
                  className="w-full px-3 py-2 rounded-xl border border-slate-300 text-xs font-mono text-slate-800 focus:outline-none focus:border-amber-500"
                />
              </div>
            )}

            {(activePanel.type === 'add' || activePanel.type === 'edit-cat') && (
              <div className={activePanel.type === 'edit-cat' ? 'sm:col-span-2' : 'lg:col-span-2'}>
                <label className="block text-[11px] font-bold text-slate-700 mb-1">
                  توضیحات راهنما (اختیاری)
                </label>
                <input
                  type="text"
                  value={draftDescription}
                  onChange={(e) => setDraftDescription(e.target.value)}
                  placeholder="شرح کوتاه درباره گزارش‌های این حوزه..."
                  className="w-full px-3 py-2 rounded-xl border border-slate-300 text-xs text-slate-700 focus:outline-none focus:border-amber-500"
                />
              </div>
            )}

            {activePanel.type === 'edit-cat' && (
              <div className="flex items-end">
                <label className="flex items-center gap-2 p-2 rounded-xl border border-slate-200 bg-slate-50 cursor-pointer text-xs font-bold text-slate-700 w-full">
                  <input
                    type="checkbox"
                    checked={draftIsActive}
                    onChange={(e) => setDraftIsActive(e.target.checked)}
                    className="w-4 h-4 rounded text-amber-600"
                  />
                  <span>نمایش فعال برای کاربران</span>
                </label>
              </div>
            )}
          </div>

          {/* Color & Icon Pickers */}
          <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3 pt-1">
            <div className="flex flex-wrap items-center gap-1.5">
              <span className="text-[11px] font-bold text-slate-600 ml-1">رنگ زبانه:</span>
              {REPORT_THEME_PALETTES.map((pal) => (
                <button
                  key={pal.key}
                  type="button"
                  onClick={() => setDraftColor(pal.key)}
                  className={`inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg text-[11px] font-bold border transition-all cursor-pointer ${
                    draftColor === pal.key
                      ? 'bg-slate-900 text-white border-slate-900'
                      : 'bg-white text-slate-600 border-slate-200 hover:bg-slate-50'
                  }`}
                >
                  <span className={`w-2.5 h-2.5 rounded-full bg-gradient-to-tr ${pal.swatchGradient}`} />
                  <span>{pal.label}</span>
                </button>
              ))}
            </div>

            {activePanel.type !== 'edit-archived' && (
              <div className="flex flex-wrap items-center gap-1">
                <span className="text-[11px] font-bold text-slate-600 ml-1">آیکون:</span>
                <button
                  type="button"
                  onClick={() => setDraftIcon(null)}
                  className={`px-2 py-1 rounded-lg text-[11px] font-bold border cursor-pointer ${
                    !draftIcon
                      ? 'bg-slate-900 text-white border-slate-900'
                      : 'bg-white text-slate-600 border-slate-200'
                  }`}
                >
                  بدون آیکون
                </button>
                {PILL_ICON_CHOICES.map((opt) => {
                  const IconComp = opt.icon
                  return (
                    <button
                      key={opt.name}
                      type="button"
                      title={opt.label}
                      onClick={() => setDraftIcon(opt.name)}
                      className={`p-1.5 rounded-lg border transition-colors cursor-pointer ${
                        draftIcon === opt.name
                          ? 'bg-amber-50 border-amber-500 text-amber-800'
                          : 'bg-white border-slate-200 text-slate-500 hover:text-slate-800'
                      }`}
                    >
                      <IconComp className="w-3.5 h-3.5" />
                    </button>
                  )
                })}
              </div>
            )}
          </div>

          <div className="flex items-center justify-end gap-2 pt-2 border-t border-slate-100">
            <button
              type="button"
              disabled={busy}
              onClick={() => setActivePanel({ type: 'none' })}
              className="px-3.5 py-1.5 rounded-xl text-xs font-bold text-slate-600 bg-slate-100 hover:bg-slate-200 cursor-pointer"
            >
              انصراف
            </button>
            <button
              type="submit"
              disabled={busy}
              className="inline-flex items-center gap-1.5 px-4 py-1.5 rounded-xl text-xs font-bold text-white bg-amber-600 hover:bg-amber-700 shadow-xs disabled:opacity-50 cursor-pointer"
            >
              {busy ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : <Check className="w-3.5 h-3.5" />}
              <span>{activePanel.type === 'add' ? 'ایجاد زبانه جدید' : 'ذخیره تغییرات'}</span>
            </button>
          </div>
        </form>
      )}

      {/* Inline Panel: Bar-Wide Style Controls */}
      {activePanel.type === 'style' && (
        <div className="bg-white rounded-2xl border border-indigo-200 shadow-sm p-4 space-y-3.5 animate-in fade-in duration-150">
          <div className="flex items-center justify-between border-b border-slate-100 pb-2.5">
            <div className="text-xs font-extrabold text-slate-800 flex items-center gap-2">
              <Palette className="w-4 h-4 text-indigo-600" />
              <span>تنظیم استایل و چیدمان نوار زبانه‌های دسته‌بندی</span>
            </div>
            <div className="flex items-center gap-2">
              <button
                type="button"
                onClick={() => setStyleDraft(DEFAULT_CATEGORY_BAR_CONFIG)}
                className="inline-flex items-center gap-1 text-[11px] font-bold text-slate-500 hover:text-indigo-700 cursor-pointer"
              >
                <RotateCcw className="w-3 h-3" />
                <span>پیش‌فرض</span>
              </button>
              <button
                type="button"
                onClick={() => setActivePanel({ type: 'none' })}
                className="p-1 rounded-lg text-slate-400 hover:text-slate-700 hover:bg-slate-100 cursor-pointer"
              >
                <X className="w-4 h-4" />
              </button>
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
            <div>
              <label className="block text-[11px] font-bold text-slate-700 mb-1">شکل دکمه‌ها</label>
              <select
                value={styleDraft.shape}
                onChange={(e) =>
                  setStyleDraft((p) => ({
                    ...p,
                    shape: e.target.value as ReportCategoryBarConfig['shape'],
                  }))
                }
                className="w-full px-3 py-2 rounded-xl border border-slate-300 text-xs font-bold text-slate-800 bg-white"
              >
                <option value="rounded">کلاسیک (گوشه‌گرد)</option>
                <option value="pill">کپسولی کامل (Pill)</option>
                <option value="underline">تب زیرخط‌دار مدرن</option>
                <option value="segmented">نوار یکپارچه (Segmented)</option>
              </select>
            </div>

            <div>
              <label className="block text-[11px] font-bold text-slate-700 mb-1">سبک رنگ دکمه فعال</label>
              <select
                value={styleDraft.fillStyle}
                onChange={(e) =>
                  setStyleDraft((p) => ({
                    ...p,
                    fillStyle: e.target.value as ReportCategoryBarConfig['fillStyle'],
                  }))
                }
                className="w-full px-3 py-2 rounded-xl border border-slate-300 text-xs font-bold text-slate-800 bg-white"
              >
                <option value="solid">پررنگ (Solid)</option>
                <option value="soft">ملایم پاستلی (Soft)</option>
                <option value="outline">حاشیه‌دار (Outline)</option>
              </select>
            </div>

            <div>
              <label className="block text-[11px] font-bold text-slate-700 mb-1">چیدمان ردیف</label>
              <select
                value={styleDraft.layout}
                onChange={(e) =>
                  setStyleDraft((p) => ({
                    ...p,
                    layout: e.target.value as ReportCategoryBarConfig['layout'],
                  }))
                }
                className="w-full px-3 py-2 rounded-xl border border-slate-300 text-xs font-bold text-slate-800 bg-white"
              >
                <option value="wrap">چندخطی (بدون اسکرول‌بار)</option>
                <option value="scroll">تک‌خطی با اسکرول افقی</option>
              </select>
            </div>

            <div className="flex items-end">
              <label className="flex items-center gap-2 p-2 rounded-xl border border-slate-200 bg-slate-50 cursor-pointer text-xs font-bold text-slate-700 w-full">
                <input
                  type="checkbox"
                  checked={styleDraft.showCounts}
                  onChange={(e) => setStyleDraft((p) => ({ ...p, showCounts: e.target.checked }))}
                  className="w-4 h-4 rounded text-indigo-600"
                />
                <span>نمایش تعداد گزارش‌ها روی زبانه</span>
              </label>
            </div>
          </div>

          <div className="flex items-center justify-end gap-2 pt-2 border-t border-slate-100">
            <button
              type="button"
              onClick={() => setActivePanel({ type: 'none' })}
              className="px-3.5 py-1.5 rounded-xl text-xs font-bold text-slate-600 bg-slate-100 hover:bg-slate-200 cursor-pointer"
            >
              انصراف
            </button>
            <button
              type="button"
              disabled={busy}
              onClick={() => handleSaveBarStyle(styleDraft)}
              className="inline-flex items-center gap-1.5 px-4 py-1.5 rounded-xl text-xs font-bold text-white bg-indigo-600 hover:bg-indigo-700 shadow-xs disabled:opacity-50 cursor-pointer"
            >
              {busy ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : <Check className="w-3.5 h-3.5" />}
              <span>اعمال و ذخیره استایل نوار</span>
            </button>
          </div>
        </div>
      )}

      {/* Inline Panel: Delete / Reassign Confirmation */}
      {activePanel.type === 'delete-cat' && (
        <div className="bg-white rounded-2xl border border-rose-200 shadow-sm p-4 space-y-3 animate-in fade-in duration-150">
          <div className="flex items-center justify-between">
            <div className="text-xs font-extrabold text-rose-800 flex items-center gap-2">
              <Trash2 className="w-4 h-4" />
              <span>حذف دسته‌بندی «{activePanel.category.title}»</span>
            </div>
            <button
              type="button"
              onClick={() => setActivePanel({ type: 'none' })}
              className="p-1 rounded-lg text-slate-400 hover:text-slate-700 cursor-pointer"
            >
              <X className="w-4 h-4" />
            </button>
          </div>

          {activePanel.category.reportCount > 0 ? (
            <div className="space-y-2.5 text-xs text-slate-700">
              <p>
                این دسته‌بندی دارای{' '}
                <strong className="text-rose-700">
                  {toPersianDigits(activePanel.category.reportCount)} گزارش
                </strong>{' '}
                است. می‌توانید ابتدا آن را موقتاً مخفی کنید یا گزارش‌ها را به یک دسته‌بندی دیگر منتقل کرده و سپس حذف نمایید:
              </p>
              <div className="flex flex-wrap items-center gap-2">
                <select
                  value={reassignTargetId}
                  onChange={(e) => setReassignTargetId(e.target.value ? Number(e.target.value) : '')}
                  className="px-3 py-1.5 rounded-xl border border-slate-300 bg-white text-xs font-bold text-slate-800"
                >
                  <option value="">انتخاب دسته‌بندی مقصد...</option>
                  {displayedCategories
                    .filter((c) => c.id !== activePanel.category.id && c.isActive)
                    .map((c) => (
                      <option key={c.id} value={c.id}>
                        {c.title}
                      </option>
                    ))}
                </select>

                <button
                  type="button"
                  disabled={busy || !reassignTargetId}
                  onClick={() =>
                    handleDeleteConfirm(
                      activePanel.category,
                      reassignTargetId ? Number(reassignTargetId) : undefined
                    )
                  }
                  className="px-3.5 py-1.5 rounded-xl bg-rose-600 hover:bg-rose-700 text-white font-bold disabled:opacity-50 cursor-pointer"
                >
                  انتقال گزارش‌ها و حذف دسته‌بندی
                </button>

                <button
                  type="button"
                  disabled={busy}
                  onClick={async () => {
                    await handleToggleActive(activePanel.category)
                    setActivePanel({ type: 'none' })
                  }}
                  className="px-3.5 py-1.5 rounded-xl bg-slate-100 hover:bg-slate-200 text-slate-700 font-bold cursor-pointer"
                >
                  مخفی‌سازی بدون حذف
                </button>
              </div>
            </div>
          ) : (
            <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-slate-600">
              <span>هیچ گزارشی در این دسته‌بندی نیست. آیا از حذف دائمی آن اطمینان دارید؟</span>
              <div className="flex items-center gap-2">
                <button
                  type="button"
                  onClick={() => setActivePanel({ type: 'none' })}
                  className="px-3 py-1.5 rounded-xl bg-slate-100 text-slate-700 font-bold cursor-pointer"
                >
                  انصراف
                </button>
                <button
                  type="button"
                  disabled={busy}
                  onClick={() => handleDeleteConfirm(activePanel.category)}
                  className="px-4 py-1.5 rounded-xl bg-rose-600 hover:bg-rose-700 text-white font-bold disabled:opacity-50 cursor-pointer"
                >
                  تایید و حذف
                </button>
              </div>
            </div>
          )}
        </div>
      )}
    </div>
  )
}
