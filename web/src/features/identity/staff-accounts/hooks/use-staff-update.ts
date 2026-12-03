'use client'

import { useQueryClient } from '@tanstack/react-query'
import {
  getGetApiV1AdminStaffIdQueryKey,
  getGetApiV1AdminStaffQueryKey,
} from '@/lib/api/generated/staff/staff'
import {
  usePatchApiV1AdminStaffId,
  usePutApiV1AdminStaffIdRoles,
} from '@/lib/api/generated/staff-update/staff-update'
import { editOutcome, ROLES_FIELDS, UPDATE_FIELDS } from '../utils/staff-edit'

// The edits of STF-11 on one account of SCR-STF-03. A 200 answers the whole account with its new ETag: the account's
// query takes that answer as the Layout says (so that a second edit sends the new version at once), and every page of
// the staff list loads again. A refusal that closes the form reloads the account, which changed or is gone.

function useEditOptions(id: string, fields: readonly string[]) {
  const client = useQueryClient()
  const account = getGetApiV1AdminStaffIdQueryKey(id)
  return {
    onSuccess: async (answer: unknown) => {
      // A load of the account still running read the row before the commit: cancelled, so that it cannot put the old
      // version and its ETag back over the answer.
      await client.cancelQueries({ queryKey: account })
      client.setQueryData(account, answer)
      void client.invalidateQueries({ queryKey: getGetApiV1AdminStaffQueryKey() })
    },
    onError: (error: unknown) => {
      if (editOutcome(error, fields).kind !== 'closes') return
      void client.invalidateQueries({ queryKey: account })
      void client.invalidateQueries({ queryKey: getGetApiV1AdminStaffQueryKey() })
    },
  }
}

/** PATCH /api/v1/admin/staff/{id} `{ name, joinedDate, workPhone }` with `If-Match` (R-USR-20, R-USR-24, DEC-132). */
export function useUpdateStaff(id: string) {
  return usePatchApiV1AdminStaffId({ mutation: useEditOptions(id, UPDATE_FIELDS) })
}

/** PUT /api/v1/admin/staff/{id}/roles `{ roleIds }` with `If-Match` (R-USR-20, R-SEC-01, R-SEC-02, R-SEC-12). */
export function useReplaceStaffRoles(id: string) {
  return usePutApiV1AdminStaffIdRoles({ mutation: useEditOptions(id, ROLES_FIELDS) })
}
