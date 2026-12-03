'use client'

import { ShieldXIcon, TriangleAlertIcon } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { useId, type Ref } from 'react'
import { RequiredMark } from '@/components/app/required-note'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import {
  Field,
  FieldDescription,
  FieldError,
  FieldLabel,
  FieldLegend,
  FieldSet,
} from '@/components/ui/field'
import { Skeleton } from '@/components/ui/skeleton'
import { useProblemText } from '@/hooks/use-problem-toast'
import type { StaffRoleDto } from '@/lib/api/generated/model'
import { problemText } from '@/lib/api/problems'
import { StaffListEmpty } from './staff-list-empty'

/** The roles the field offers: loading, failed (with its retry), or the list (DEC-160). */
export interface RolesOptions {
  roles: StaffRoleDto[] | undefined
  error: unknown
  retrying: boolean
  retry: () => void
}

/**
 * Presentational: the field "Vai trò" of SCR-STF-02 and of the dialog "Sửa vai trò" of SCR-STF-03 (R-SEC-01, R-SEC-12):
 * one checkbox per role the user may give, in the API's order; its legend marked required, its hint, its error (of the
 * schema, or of the API on `#/roleIds`) before the boxes. Loading: six rows of Skeleton; no role: an Empty with
 * `emptyDescription`; a failed load: the problem's text with "Thử lại", and `errorDescription` only under the web's
 * own text. `firstBox` takes the first checkbox, which a refusal focuses.
 */
export function StaffCreateRolesField({
  options,
  value,
  onChange,
  error,
  emptyDescription,
  errorDescription,
  firstBox,
}: {
  options: RolesOptions
  value: readonly string[]
  onChange: (value: string[]) => void
  error?: string
  emptyDescription: string
  errorDescription: string
  firstBox?: Ref<HTMLButtonElement>
}) {
  const t = useTranslations()
  const text = useProblemText()
  const id = useId()
  const { roles } = options

  if (options.error && !roles) {
    return (
      <StaffListEmpty
        tone="error"
        icon={<TriangleAlertIcon aria-hidden />}
        title={text(options.error)}
        description={'key' in problemText(options.error) ? errorDescription : undefined}
        action={
          <Button variant="outline" onClick={options.retry} disabled={options.retrying}>
            {t('admin.retry')}
          </Button>
        }
      />
    )
  }
  if (roles?.length === 0) {
    return (
      <StaffListEmpty
        icon={<ShieldXIcon aria-hidden />}
        title={t('staff.create.noRoles.title')}
        description={emptyDescription}
      />
    )
  }

  return (
    <FieldSet data-invalid={error ? true : undefined} aria-busy={roles ? undefined : true}>
      <FieldLegend variant="label">
        {t('staff.list.columns.roles')}
        <RequiredMark />
      </FieldLegend>
      <FieldDescription id={`${id}-hint`}>{t('staff.create.rolesHint')}</FieldDescription>
      {error && <FieldError id={`${id}-error`}>{error}</FieldError>}
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        {roles
          ? roles.map((role, index) => (
              <Field key={role.id} orientation="horizontal">
                <Checkbox
                  ref={index === 0 ? firstBox : undefined}
                  id={`${id}-${role.id}`}
                  checked={value.includes(role.id)}
                  onCheckedChange={(checked) =>
                    onChange(
                      checked === true
                        ? [...value, role.id]
                        : value.filter((roleId) => roleId !== role.id),
                    )
                  }
                  aria-invalid={error ? true : undefined}
                  aria-describedby={[`${id}-hint`, error && `${id}-error`]
                    .filter(Boolean)
                    .join(' ')}
                />
                <FieldLabel htmlFor={`${id}-${role.id}`} className="font-normal">
                  {role.name}
                </FieldLabel>
              </Field>
            ))
          : Array.from({ length: 6 }, (_, index) => <Skeleton key={index} className="h-5 w-40" />)}
      </div>
    </FieldSet>
  )
}
