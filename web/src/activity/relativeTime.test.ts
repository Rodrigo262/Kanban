import { describe, expect, it } from 'vitest'
import { relativeTime } from './relativeTime'

const now = new Date('2026-12-12T12:00:00Z')
const ago = (seconds: number) => new Date(now.getTime() - seconds * 1000)

describe('relativeTime', () => {
  it.each([
    [10, 'just now'],
    [90, '2 minutes ago'],
    [3 * 3600, '3 hours ago'],
    [26 * 3600, 'yesterday'],
  ])('%i seconds ago reads as "%s"', (seconds, expected) => {
    expect(relativeTime(ago(seconds), now)).toBe(expected)
  })
})
