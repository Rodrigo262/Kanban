import type { Card } from '../api/types'

interface CardFaceProps {
  card: Card
  lifted?: boolean
}

/** A card drawn as a library index card: title above the red rule, notes on blue lines. */
export function CardFace({ card, lifted = false }: CardFaceProps) {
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
        <p className="ruled mt-1 text-sm leading-6 text-ink-soft">{card.description}</p>
      ) : (
        <div className="h-3" aria-hidden="true" />
      )}
    </article>
  )
}
