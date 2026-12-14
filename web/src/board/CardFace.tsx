import type { Card, Member } from '../api/types'
import { Initials } from '../people/Initials'

interface CardFaceProps {
  card: Card
  /** The member the card is assigned to, if any. */
  assignee?: Member
  lifted?: boolean
}

/** A card drawn as a library index card: title above the red rule, notes on blue lines. */
export function CardFace({ card, assignee, lifted = false }: CardFaceProps) {
  return (
    <article
      className={`rounded-[3px] bg-paper px-3 pt-2.5 pb-1 text-ink ${
        lifted ? 'rotate-[-1.5deg] shadow-lifted' : 'shadow-paper'
      }`}
    >
      <div className="flex items-baseline justify-between gap-3 pb-1.5">
        <h3 className="text-[0.95rem] leading-snug font-medium">{card.title}</h3>
        <span
          className="shrink-0 text-[0.7rem] text-ink-soft tabular-nums"
          title={`Version ${card.version}. A move made with an older version is rejected.`}
        >
          v{card.version}
        </span>
      </div>
      <div className="h-px bg-rule-red" aria-hidden="true" />
      {card.description ? (
        <p className="ruled mt-1 line-clamp-3 text-sm leading-6 text-ink-soft">{card.description}</p>
      ) : (
        <div className="h-3" aria-hidden="true" />
      )}
      {assignee ? (
        <div className="flex justify-end pt-1 pb-1">
          <Initials name={assignee.displayName} size="sm" label={`Assigned to ${assignee.displayName}`} />
        </div>
      ) : null}
    </article>
  )
}
