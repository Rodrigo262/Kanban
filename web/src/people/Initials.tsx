/** "Ana Pérez" → "AP", "bea" → "B". */
function initialsOf(name: string) {
  const words = name.trim().split(/\s+/).filter(Boolean)
  return words
    .slice(0, 2)
    .map((w) => w[0]!.toUpperCase())
    .join('')
}

interface InitialsProps {
  name: string
  size?: 'sm' | 'md'
  /** Read out instead of the name, e.g. "Assigned to Ana". */
  label?: string
}

/** A person as their initials, stamped in ink like a librarian's initials on a card. */
export function Initials({ name, size = 'md', label }: InitialsProps) {
  return (
    <span
      role="img"
      aria-label={label ?? name}
      title={name}
      className={`inline-flex shrink-0 items-center justify-center rounded-full border border-pen/60 font-medium text-pen ${
        size === 'sm' ? 'size-6 text-[0.65rem]' : 'size-8 text-xs'
      }`}
    >
      {initialsOf(name)}
    </span>
  )
}
