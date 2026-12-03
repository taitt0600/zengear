'use client'

import { UserCogIcon } from 'lucide-react'
import { usePathname, useRouter, useSearchParams } from 'next/navigation'
import { useTranslations } from 'next-intl'
import { useEffect, useState } from 'react'
import { Button } from '@/components/ui/button'
import { useStaffAccountState } from '../hooks/staff-account-context'
import { StaffAccountRow } from './staff-account-row'
import { StaffRolesCell } from './staff-roles-cell'
import { StaffRolesDialog } from './staff-roles-dialog'

/** The query of SCR-STF-01's row item "Sửa vai trò", which opens the dialog when the page loads. */
const EDIT_ROLES = 'roles'

/**
 * The row "Vai trò" of the card "Tài khoản" (SCR-STF-03): one badge per role and, with `staff.update` on a PENDING or
 * ACTIVE account that is not the user's own (R-USR-20), "Sửa vai trò" with its dialog. Opened with `?edit=roles` (the
 * row menu of SCR-STF-01), the dialog opens once the account has loaded if it may be edited then, and the query leaves
 * the URL without a new history entry either way; otherwise the page only shows.
 */
export function StaffRolesRow() {
  const t = useTranslations('staff')
  const { account, etag, canUpdate, isOwn } = useStaffAccountState()
  const [open, setOpen] = useState(false)
  const router = useRouter()
  const pathname = usePathname()
  const searchParams = useSearchParams()
  const editable =
    account !== undefined &&
    canUpdate &&
    !isOwn &&
    (account.status === 'ACTIVE' || account.status === 'PENDING')
  const asked = searchParams.get('edit') === EDIT_ROLES
  const loaded = account !== undefined
  // Answered while rendering, once, when the account has loaded (React's state from an earlier render), not in an
  // effect: the dialog opens only if the account may be edited at that moment, so that a later change of the account
  // (restored, say) never opens it. The effect below only takes the query out of the URL.
  const [answered, setAnswered] = useState(false)
  if (asked && loaded && !answered) {
    setAnswered(true)
    if (editable) setOpen(true)
  }

  useEffect(() => {
    if (!asked || !loaded) return
    const rest = new URLSearchParams(searchParams)
    rest.delete('edit')
    const query = rest.toString()
    router.replace(`${pathname}${query ? `?${query}` : ''}${window.location.hash}`, {
      scroll: false,
    })
  }, [asked, loaded, pathname, router, searchParams])

  if (!account) return null
  return (
    <StaffAccountRow
      label={t('list.columns.roles')}
      action={
        editable && (
          <StaffRolesDialog
            account={account}
            etag={etag}
            open={open}
            onOpenChange={setOpen}
            trigger={
              <Button variant="outline" size="sm">
                <UserCogIcon data-icon="inline-start" aria-hidden />
                {t('account.accountCard.editRoles')}
              </Button>
            }
          />
        )
      }
    >
      <StaffRolesCell roles={account.roles} />
    </StaffAccountRow>
  )
}
