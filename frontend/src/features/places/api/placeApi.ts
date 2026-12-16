import { http } from '@/shared/api/http'
import type { Place, Data, ImageItem } from '../schemas/placeSchema'
export const path = (id: string) => 'places/' + id
export const image = (p: Place, i: ImageItem) => '/api/v1/' + path(p.id) + '/images/' + i.id
export const match = (p: Place) => ({ headers: { 'If-Match': '"' + p.version + '"' } })
export const list = async (params: object) => (await http.get<Place[]>('places', { params })).data
export const get = async (id: string) => (await http.get<Place>(path(id))).data
export const save = async (data: Data, p?: Place) =>
  (p ? await http.patch<Place>(path(p.id), data, match(p)) : await http.post<Place>('places', data))
    .data
export const remove = (p: Place) => http.delete(path(p.id), match(p))
export async function album(p: Place, body: FormData | Partial<ImageItem> | null, i?: ImageItem) {
  const url = path(p.id) + '/images'
  if (!i) return (await http.post<Place>(url, body, match(p))).data
  const item = url + '/' + i.id
  return (
    body ? await http.patch<Place>(item, body, match(p)) : await http.delete<Place>(item, match(p))
  ).data
}
