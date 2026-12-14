import { useState, type FormEvent, type ReactNode } from 'react'
import { Link, Navigate, useLocation } from 'react-router'
import { api, ApiError } from '../api/client'
import type { AuthResponse } from '../api/types'
import { session } from './session'
import { useSession } from './useSession'

interface Field {
  name: string
  label: string
  type: 'email' | 'password' | 'text'
  autoComplete: string
  hint?: string
}

interface AuthPageProps {
  title: string
  fields: Field[]
  submitLabel: string
  submit: (values: Record<string, string>) => Promise<AuthResponse>
  footer: ReactNode
}

/** Sign-in and sign-up share this page: a single index card on the desk. */
export function AuthPage({ title, fields, submitLabel, submit, footer }: AuthPageProps) {
  const current = useSession()
  const location = useLocation()
  const [values, setValues] = useState<Record<string, string>>({})
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({})
  const [error, setError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  if (current.status === 'signedIn') {
    const from = (location.state as { from?: string } | null)?.from
    return <Navigate to={from ?? '/'} replace />
  }

  const onSubmit = async (event: FormEvent) => {
    event.preventDefault()
    setSaving(true)
    setError(null)
    setFieldErrors({})
    try {
      session.signIn(await submit(values))
    } catch (e) {
      if (e instanceof ApiError && e.problem.errors) setFieldErrors(e.problem.errors)
      else setError(e instanceof Error ? e.message : 'Something went wrong. Try again.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <main className="flex min-h-dvh items-start justify-center px-4 pt-[12vh] pb-12">
      <div className="w-full max-w-sm">
        <p className="mb-3 font-condensed text-xl font-extrabold text-ink-soft">Kanban</p>
        <form onSubmit={onSubmit} noValidate className="rounded-[3px] bg-paper px-6 pt-5 pb-6 shadow-lifted">
          <h1 className="font-condensed text-5xl leading-none font-extrabold">{title}</h1>
          <div className="mt-3 h-px bg-rule-red" aria-hidden="true" />

          <div className="mt-5 space-y-4">
            {fields.map((field) => {
              const errors = fieldErrors[field.name]
              const describedBy = errors ? `${field.name}-error` : field.hint ? `${field.name}-hint` : undefined
              return (
                <div key={field.name}>
                  <label htmlFor={field.name} className="block text-sm font-medium">
                    {field.label}
                  </label>
                  <input
                    id={field.name}
                    name={field.name}
                    type={field.type}
                    autoComplete={field.autoComplete}
                    value={values[field.name] ?? ''}
                    onChange={(e) => setValues((v) => ({ ...v, [field.name]: e.target.value }))}
                    aria-invalid={errors ? true : undefined}
                    aria-describedby={describedBy}
                    className="mt-1 w-full border-0 border-b border-rule-blue bg-transparent px-0 py-1.5 text-base focus:border-pen focus:ring-0 focus:outline-none aria-invalid:border-rule-red"
                  />
                  {errors ? (
                    <p id={`${field.name}-error`} className="mt-1 text-sm text-rule-red">
                      {errors.join(' ')}
                    </p>
                  ) : field.hint ? (
                    <p id={`${field.name}-hint`} className="mt-1 text-sm text-ink-soft">
                      {field.hint}
                    </p>
                  ) : null}
                </div>
              )
            })}
          </div>

          {error ? (
            <p role="alert" className="mt-4 text-sm text-rule-red">
              {error}
            </p>
          ) : null}

          <button
            type="submit"
            disabled={saving}
            className="mt-6 w-full rounded-[3px] bg-pen px-4 py-2.5 text-sm font-medium text-paper hover:bg-pen/90 disabled:opacity-60"
          >
            {submitLabel}
          </button>
        </form>
        <p className="mt-4 text-sm text-ink-soft">{footer}</p>
      </div>
    </main>
  )
}

const linkClass = 'font-medium text-pen underline underline-offset-2'

export function LoginPage() {
  return (
    <AuthPage
      title="Sign in"
      submitLabel="Sign in"
      fields={[
        { name: 'email', label: 'Email', type: 'email', autoComplete: 'email' },
        { name: 'password', label: 'Password', type: 'password', autoComplete: 'current-password' },
      ]}
      submit={(v) => api.login({ email: v.email ?? '', password: v.password ?? '' })}
      footer={
        <>
          New here?{' '}
          <Link to="/register" className={linkClass}>
            Create an account
          </Link>
        </>
      }
    />
  )
}

export function RegisterPage() {
  return (
    <AuthPage
      title="Create an account"
      submitLabel="Create account"
      fields={[
        { name: 'displayName', label: 'Name', type: 'text', autoComplete: 'name', hint: 'Shown to the people you share boards with.' },
        { name: 'email', label: 'Email', type: 'email', autoComplete: 'email' },
        { name: 'password', label: 'Password', type: 'password', autoComplete: 'new-password', hint: 'At least 8 characters.' },
      ]}
      submit={(v) => api.register({ email: v.email ?? '', password: v.password ?? '', displayName: v.displayName ?? '' })}
      footer={
        <>
          Already have an account?{' '}
          <Link to="/login" className={linkClass}>
            Sign in
          </Link>
        </>
      }
    />
  )
}
