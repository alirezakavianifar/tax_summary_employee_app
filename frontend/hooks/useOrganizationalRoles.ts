'use client'

import { useCallback, useEffect, useMemo, useState } from 'react'
import { rolesApi, type RoleDto } from '@/lib/api/roles'
import {
  ALL_GENERAL_ROLES,
  ORGANIZATIONAL_ROLES,
  mapRolesToMenuRoleDefs,
  type MenuRoleDef,
} from '@/lib/constants/menuRoles'

let cachedRoles: RoleDto[] | null = null
let inflightPromise: Promise<RoleDto[]> | null = null

export function invalidateOrganizationalRolesCache() {
  cachedRoles = null
  inflightPromise = null
}

async function fetchActiveRolesShared(force = false): Promise<RoleDto[]> {
  if (!force && cachedRoles) {
    return cachedRoles
  }
  if (!force && inflightPromise) {
    return inflightPromise
  }
  inflightPromise = rolesApi
    .getActiveRoles()
    .then((data) => {
      cachedRoles = data || []
      return cachedRoles
    })
    .finally(() => {
      inflightPromise = null
    })
  return inflightPromise
}

export function useOrganizationalRoles(options?: { alwaysRefreshOnMount?: boolean }) {
  const alwaysRefresh = options?.alwaysRefreshOnMount ?? false
  const [rawRoles, setRawRoles] = useState<RoleDto[] | null>(cachedRoles)
  const [loading, setLoading] = useState<boolean>(!cachedRoles)

  const refreshRoles = useCallback(async () => {
    try {
      setLoading(true)
      const data = await fetchActiveRolesShared(true)
      setRawRoles(data)
    } catch (err) {
      console.warn('Failed to load active roles from /api/roles; using fallback role definitions.', err)
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    let active = true
    fetchActiveRolesShared(alwaysRefresh)
      .then((data) => {
        if (active) setRawRoles(data)
      })
      .catch((err) => {
        console.warn('Failed to load active roles from /api/roles; using fallback role definitions.', err)
      })
      .finally(() => {
        if (active) setLoading(false)
      })
    return () => {
      active = false
    }
  }, [alwaysRefresh])

  const organizationalRoles: MenuRoleDef[] = useMemo(() => {
    if (!rawRoles || rawRoles.length === 0) return ORGANIZATIONAL_ROLES
    return mapRolesToMenuRoleDefs(rawRoles)
  }, [rawRoles])

  const adminTitle = useMemo(() => {
    const admin = rawRoles?.find((r) => r.name.toLowerCase() === 'admin')
    return admin?.title || 'مدیر ارشد سامانه'
  }, [rawRoles])

  const allGeneralRoleKeys = useMemo(() => {
    if (!rawRoles || rawRoles.length === 0) return ALL_GENERAL_ROLES
    const activeKeys = [...rawRoles]
      .filter((r) => r.isActive)
      .sort((a, b) => a.displayOrder - b.displayOrder || a.name.localeCompare(b.name))
      .map((r) => r.name)
    if (!activeKeys.some((k) => k.toLowerCase() === 'admin')) {
      activeKeys.unshift('Admin')
    }
    return activeKeys
  }, [rawRoles])

  return {
    roles: rawRoles || [],
    organizationalRoles,
    allGeneralRoleKeys,
    adminTitle,
    loading,
    refreshRoles,
  }
}
