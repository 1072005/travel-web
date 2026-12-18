import { http } from '@/shared/api/http'
import type { Place } from '@/features/places/schemas/placeSchema'
import { image } from '@/features/places/api/placeApi'
export type Stop = {
  hotelLeg?: 'start' | 'return' | 'only'
  slotId?: string
  place: Place
  startTime: string
  endTime: string
  note: string
}
export type Day = {
  hotel?: Place | null
  localDate: string
  title: string
  version: string
  updatedAt: string
  items: Stop[]
}
export const loadDays = async () =>
  (await http.get<{ days: Day[]; title: string; googleKey: string }>('itinerary')).data
export const photo = (p: Place) => {
  const i = p.images.find((i) => i.isCover)
  return i ? image(p, i) : ''
}
export function roundTrip(items: Stop[], hotel?: Place | null): Stop[] {
  if (!hotel) return items
  const endpoint: Stop = { place: hotel, startTime: '', endTime: '', note: '', hotelLeg: 'only' }
  if (!items.length) return [endpoint]
  const stops = items.slice()
  if (items[0].place.id !== hotel.id) stops.unshift({ ...endpoint, hotelLeg: 'start' })
  if (items.at(-1)!.place.id !== hotel.id) stops.push({ ...endpoint, hotelLeg: 'return' })
  return stops
}
export const time = (s: Stop) =>
  s.hotelLeg ? '旅館 · 起點與終點' : s.startTime.slice(0, 5) + ' – ' + s.endTime.slice(0, 5)
export const dateLabel = (date: string) =>
  new Date(date + 'T12:00:00')
    .toLocaleDateString('zh-TW', { month: 'numeric', day: 'numeric', weekday: 'short' })
    .replace(/[()（）週]/g, ' ')
    .trim()
export const saveDay = (day: Day, remove = false) => {
  const url = 'itinerary/' + day.localDate
  const config = day.version ? { headers: { 'If-Match': '"' + day.version + '"' } } : {}
  return remove
    ? http.delete(url, config)
    : http.put(
        url,
        {
          title: day.title,
          items: day.items.map((s) => ({
            slotId: s.slotId,
            placeId: s.place.id,
            startTime: s.startTime.slice(0, 5) + ':00',
            endTime: s.endTime.slice(0, 5) + ':00',
            note: s.note,
          })),
        },
        config,
      )
}
export function move(day: Day, index: number, by: number) {
  const items = day.items.slice()
  const next = index + by
  if (!items[next]) return day
  const a = items[index],
    b = items[next]
  items[index] = { ...b, startTime: a.startTime, endTime: a.endTime }
  items[next] = { ...a, startTime: b.startTime, endTime: b.endTime }
  return { ...day, items }
}
export const hasPoint = (s: Stop) => s.place.data.latitude != null && s.place.data.longitude != null
export const point = (s: Stop) => ({ lat: s.place.data.latitude!, lng: s.place.data.longitude! })
export function navigation(stops: Stop[]) {
  const values = stops.map((s) =>
    hasPoint(s)
      ? Object.values(point(s)).join(',')
      : s.place.data.name + ' ' + (s.place.data.address || ''),
  )
  const params = new URLSearchParams({
    api: '1',
    destination: values.at(-1) || '',
    travelmode: 'driving',
  })
  if (values.length > 1) params.set('origin', values[0])
  if (values.length > 2) params.set('waypoints', values.slice(1, -1).join('|'))
  return 'https://www.google.com/maps/dir/?' + params.toString()
}
