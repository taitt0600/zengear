'use client'

import { useCurrentUser } from '@/features/identity/access'

/**
 * Whether the user may change the details and roles of staff accounts (`staff.update`, STF-11), on SCR-STF-01 and
 * SCR-STF-03: only hides the commands, the API still checks (R-SEC-03), keeps them within the user's scope (R-SEC-12)
 * and refuses the user's own account (R-USR-20).
 */
export function useCanUpdateStaff(): boolean {
  return useCurrentUser().permissions.includes('staff.update')
}
