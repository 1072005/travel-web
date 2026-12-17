import { http } from '@/shared/api/http'
export type Member = { alias: string; photo: boolean; displayName?: string | null }
export type Board = {
  title: string | null
  version: string
  people: Member[]
  editors: string[]
  lastEdit: string | null
}
export const board = async () => (await http.get<Board>('companions')).data
export async function invite(userName: string) {
  const { data } = await http.post<{ id: string; token: string }>('companions/invite', { userName })
  return location.origin + '/join#' + new URLSearchParams({ ...data, userName }).toString()
}
export const join = (id: string, token: string, password: string) =>
  http.post('companions/join', { id, token, password })
export const rename = (title: string, version: string) =>
  http.put(
    'companions/title',
    { title },
    version ? { headers: { 'If-Match': '"' + version + '"' } } : {},
  )
export function upload(id: string, file: File) {
  const data = new FormData()
  data.set('file', file)
  return http.post('companions/' + id + '/avatar', data)
}
