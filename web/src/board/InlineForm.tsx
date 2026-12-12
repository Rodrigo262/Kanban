import { useState, type FormEvent } from 'react'

interface InlineFormProps {
  /** "quiet" for in-board additions, "primary" for the main action of a page. */
  tone?: 'quiet' | 'primary'
  /** Text of the button that opens the form, e.g. "Add a card". */
  openLabel: string
  /** Text of the submit button, e.g. "Add card". */
  submitLabel: string
  inputLabel: string
  placeholder: string
  onSubmit: (value: string) => Promise<unknown>
}

/** A quiet "Add …" button that turns into a one-field form, like writing on a blank card. */
export function InlineForm({ tone = 'quiet', openLabel, submitLabel, inputLabel, placeholder, onSubmit }: InlineFormProps) {
  const [open, setOpen] = useState(false)
  const [value, setValue] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  if (!open) {
    return (
      <button
        type="button"
        onClick={() => setOpen(true)}
        className={
          tone === 'primary'
            ? 'rounded-[3px] bg-pen px-4 py-2 text-sm font-medium text-paper hover:bg-pen/90'
            : 'w-full rounded-[3px] px-2 py-1.5 text-left text-sm text-ink-soft hover:bg-desk-deep hover:text-ink'
        }
      >
        {openLabel}
      </button>
    )
  }

  const close = () => {
    setOpen(false)
    setValue('')
    setError(null)
  }

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    if (!value.trim()) {
      setError(`${inputLabel} can't be empty.`)
      return
    }
    setSaving(true)
    try {
      await onSubmit(value.trim())
      setValue('')
      setError(null)
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Saving failed. Try again.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <form onSubmit={submit} className="space-y-2">
      <input
        autoFocus
        aria-label={inputLabel}
        placeholder={placeholder}
        value={value}
        onChange={(e) => setValue(e.target.value)}
        onKeyDown={(e) => e.key === 'Escape' && close()}
        className="w-full rounded-[3px] border border-ink/20 bg-paper px-3 py-2 text-sm shadow-paper placeholder:text-ink-soft/70 focus:border-pen focus:outline-none"
      />
      {error ? (
        <p role="alert" className="text-sm text-rule-red">
          {error}
        </p>
      ) : null}
      <div className="flex gap-2">
        <button
          type="submit"
          disabled={saving}
          className="rounded-[3px] bg-pen px-3 py-1.5 text-sm font-medium text-paper hover:bg-pen/90 disabled:opacity-60"
        >
          {submitLabel}
        </button>
        <button type="button" onClick={close} className="px-2 py-1.5 text-sm text-ink-soft hover:text-ink">
          Cancel
        </button>
      </div>
    </form>
  )
}
