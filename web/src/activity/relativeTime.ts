const format = new Intl.RelativeTimeFormat('en', { numeric: 'auto' })

const units: [Intl.RelativeTimeFormatUnit, number][] = [
  ['day', 86_400],
  ['hour', 3_600],
  ['minute', 60],
]

/** "now", "3 minutes ago", "yesterday"… for a moment in the past. */
export function relativeTime(date: Date, now: Date): string {
  const seconds = Math.round((date.getTime() - now.getTime()) / 1000)
  if (Math.abs(seconds) < 45) return 'just now'
  for (const [unit, size] of units) {
    // Round the magnitude: Math.round(-1.5) is -1, which would turn 90 s into "1 minute ago".
    if (Math.abs(seconds) >= size || unit === 'minute')
      return format.format(Math.sign(seconds) * Math.round(Math.abs(seconds) / size), unit)
  }
  return 'just now'
}
