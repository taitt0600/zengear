'use client'

import { useCurrentUser } from '@/features/identity/access'
import { etagOf } from '@/lib/api/concurrency'
import { useGetApiV1AdminStaffId } from '@/lib/api/generated/staff/staff'
import { ApiError } from '@/lib/api/problems'
import { useCanDisableStaff } from './use-can-disable-staff'
import { useCanUpdateStaff } from './use-can-update-staff'

/**
 * The state of SCR-STF-03 (STF-01, STF-02, STF-09, STF-11): GET /api/v1/admin/staff/{id} with its ETag, the version
 * approve, reject, withdraw and the edits send back (DEC-140 (2)), and whether the user may lock or restore it and edit
 * its details and roles. Hiding only: the API checks the permission and refuses the user's own account (R-SEC-03,
 * R-USR-12, R-USR-20).
 */
export function useStaffAccount(id: string) {
  const me = useCurrentUser()
  const canDisable = useCanDisableStaff()
  const canUpdate = useCanUpdateStaff()
  const query = useGetApiV1AdminStaffId(id)
  const account = query.data?.data
  // A 404 wins over what the cache still holds: the account is gone (a reload after a refused command).
  const notFound = query.error instanceof ApiError && query.error.status === 404

  return {
    id,
    account: notFound ? undefined : account,
    etag: query.data ? etagOf(query.data.headers) : undefined,
    notFound,
    // A failed refresh of an account already shown keeps it: the problem shows only when there is nothing to show,
    // or when it is a 404.
    error: notFound || !account ? query.error : null,
    loading: !account && !query.error,
    isFetching: query.isFetching,
    retry: () => void query.refetch(),
    canDisable,
    canUpdate,
    isOwn: account?.id === me.id,
  }
}

export type StaffAccount = ReturnType<typeof useStaffAccount>
