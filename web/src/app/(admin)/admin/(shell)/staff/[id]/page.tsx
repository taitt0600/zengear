import type { Metadata } from 'next'
import { getTranslations } from 'next-intl/server'
import {
  StaffAccountActivitySection,
  StaffAccountDetailsSection,
  StaffAccountHeadingSection,
  StaffAccountLayout,
  StaffAccountLoginSection,
  StaffAccountNavSection,
  StaffAccountNoticeSection,
  StaffAccountProvider,
} from '@/features/identity/staff-accounts'
import { RequirePermission } from '@/features/shell/admin'

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations('staff.account')
  return { title: t('title') }
}

/**
 * SCR-STF-03 Staff account (STF-01, STF-02, STF-09, STF-13): one account, its staff profile and its sign-in account in
 * two cards, and its activity for a holder of staff.activity.read, with a section navigation, the way to lock or restore it, or to approve, reject or withdraw it while it waits
 * for approval, for a user who holds staff.read. The id comes from the URL, not from the API, so it is encoded before it goes into the API's path
 * (docs/FRONTEND.md, Data from the API); the API answers 404 for an id it does not know.
 */
export default async function StaffAccountPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params
  return (
    <RequirePermission permission="staff.read">
      <StaffAccountProvider id={encodeURIComponent(id)}>
        <StaffAccountLayout
          heading={<StaffAccountHeadingSection />}
          notice={<StaffAccountNoticeSection />}
          nav={<StaffAccountNavSection />}
          details={<StaffAccountDetailsSection />}
          account={<StaffAccountLoginSection />}
          activity={<StaffAccountActivitySection />}
        />
      </StaffAccountProvider>
    </RequirePermission>
  )
}
