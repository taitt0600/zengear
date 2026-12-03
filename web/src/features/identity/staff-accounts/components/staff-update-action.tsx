'use client'

import { PencilIcon } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { useStaffAccountState } from '../hooks/staff-account-context'
import { StaffUpdateSheet } from './staff-update-sheet'

/**
 * "Cập nhật thông tin" of the card "Hồ sơ nhân viên" (SCR-STF-03, STF-11) with its sheet: with `staff.update`, on every
 * status but ANONYMIZED, not on the user's own account (R-USR-20, DEC-132 (4)). Hiding only: the API decides.
 */
export function StaffUpdateAction() {
  const t = useTranslations('staff.account')
  const { account, etag, canUpdate, isOwn } = useStaffAccountState()
  const [open, setOpen] = useState(false)
  if (!account || !canUpdate || isOwn || account.status === 'ANONYMIZED') return null

  return (
    <StaffUpdateSheet
      account={account}
      etag={etag}
      open={open}
      onOpenChange={setOpen}
      trigger={
        <Button variant="outline" size="sm">
          <PencilIcon data-icon="inline-start" aria-hidden />
          {t('update')}
        </Button>
      }
    />
  )
}
