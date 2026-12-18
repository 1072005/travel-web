import { expect, test } from 'vitest'
import { roundTrip, type Stop } from '../../src/features/itinerary/api/days'
const stop = (id: string) => ({ place: { id } }) as Stop
test('旅館只補缺少的出發或返回端點，保留途中回訪', () => {
  const a = stop('a'),
    h = stop('h'),
    b = stop('b')
  const route = (stops: Stop[]) => roundTrip(stops, h.place).map((s) => s.place.id)
  expect(route([])).toEqual(['h'])
  expect(route([h])).toEqual(['h'])
  expect(route([h, a])).toEqual(['h', 'a', 'h'])
  expect(route([a, h])).toEqual(['h', 'a', 'h'])
  expect(route([h, a, h])).toEqual(['h', 'a', 'h'])
  expect(route([a, h, b])).toEqual(['h', 'a', 'h', 'b', 'h'])
  expect(roundTrip([a, b])).toEqual([a, b])
})
