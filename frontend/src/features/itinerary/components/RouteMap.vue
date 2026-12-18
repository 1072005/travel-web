<script setup lang="ts">
/// <reference types="google.maps" />
import { computed, ref, onMounted, onBeforeUnmount, watch } from 'vue'
import L from 'leaflet'
import 'leaflet/dist/leaflet.css'
import { Search, Navigation, Route, MapPin } from '@lucide/vue'
import { point, hasPoint, photo, time, navigation, type Stop } from '../api/days'
const props = defineProps<{
  hotelId?: string
  comparison: Stop[]
  items: Stop[]
  active: number
  googleKey: string
}>()
const emit = defineEmits<{ pick: [index: number] }>()
const host = ref<HTMLDivElement>(),
  query = ref(''),
  status = ref(''),
  failed = ref(false),
  routing = ref(false),
  road = ref(false)
const points = computed(() =>
  props.items.flatMap((stop, index) => (hasPoint(stop) ? [{ stop, index, pos: point(stop) }] : [])),
)
function visible(stop: Stop) {
  return (
    stop.hotelLeg !== 'return' &&
    (stop.hotelLeg !== 'start' || props.items.at(-1)?.hotelLeg === 'return')
  )
}
const visiblePins = computed(() => points.value.filter((p) => visible(p.stop)))
function label(items: Stop[], index: number) {
  const stop = items[index]
  return stop.hotelLeg ? 'H' : String(index + 1 - (items[0]?.hotelLeg === 'start' ? 1 : 0))
}
const selected = computed(() => props.items[props.active])
const matches = computed(() =>
  props.items
    .map((stop, index) => ({ stop, index }))
    .filter(
      ({ stop }) =>
        visible(stop) &&
        (stop.place.data.name + ' ' + stop.place.data.address).includes(query.value.trim()),
    ),
)
let map: L.Map | undefined,
  gm: google.maps.Map | undefined,
  route: L.Polyline | undefined,
  gline: google.maps.Polyline | undefined
let resize: ResizeObserver | undefined
const card = ref({ x: 0, y: 0, arrow: 0 })
const markers: HTMLElement[] = []
// Displace only the labels. The route vertices stay at the true coordinates.
function separateMarkers() {
  const gap = window.innerWidth <= 1000 ? 35 : 46
  const used: { x: number; y: number }[] = []
  const box = host.value?.getBoundingClientRect()
  if (!box?.width) return
  markers.forEach((el) => (el.style.translate = 'none'))
  const boxes = markers.map((el) => el.getBoundingClientRect())
  boxes.forEach((rect, index) => {
    const x = rect.left + rect.width / 2,
      y = rect.top + rect.height / 2
    let dx = 0,
      dy = 0
    for (let radius = 0; radius < 300; radius += 6) {
      let clear = false
      for (let n = 0; n < 12; n++) {
        dx = Math.round(radius * Math.cos((n * Math.PI) / 6))
        dy = Math.round(radius * Math.sin((n * Math.PI) / 6))
        if (x + dx < box.left + 16 || x + dx > box.right - 16) continue
        if (used.every((p) => Math.hypot(p.x - x - dx, p.y - y - dy) >= gap)) {
          clear = true
          break
        }
      }
      if (clear) break
      if (x < box.left || x > box.right) break
    }
    used.push({ x: x + dx, y: y + dy })
    markers[index].style.translate = dx || dy ? dx + 'px ' + dy + 'px' : 'none'
  })
}
function position() {
  separateMarkers()
  const target = points.value.find((p) => p.index === props.active)
  if (!target || !host.value) return
  const el = markers[props.active]
  const box = host.value.getBoundingClientRect()
  const rect = el?.getBoundingClientRect()
  if (rect) {
    const px = rect.left - box.left + rect.width / 2,
      margin = Math.min(173, box.width / 2)
    const x = Math.max(margin, Math.min(box.width - margin, px))
    card.value = { x, y: rect.top - box.top, arrow: px - x }
  }
}
function pick(i: number) {
  query.value = ''
  emit('pick', i)
}
function highlight() {
  markers.forEach((m, i) => m.classList.toggle('chosen', i === props.active))
  const target = points.value.find((p) => p.index === props.active)
  if (target && map) {
    const pixel = map.latLngToContainerPoint(target.pos)
    const size = map.getSize()
    if (pixel.y < 170 || pixel.y > size.y - 100 || pixel.x < 32 || pixel.x > size.x - 32)
      map.panTo(target.pos)
  } else if (target && gm && !gm.getBounds()?.contains(target.pos)) gm.panTo(target.pos)
  requestAnimationFrame(position)
}
function pin(index: number) {
  const div = document.createElement('button')
  div.type = 'button'
  const hotel = props.items[index].place.id === props.hotelId
  div.className = hotel ? 'stop-pin hotel-pin' : 'stop-pin'
  div.setAttribute(
    'aria-label',
    (hotel ? '旅館起終點 ' : '第 ' + label(props.items, index) + ' 站 ') +
      props.items[index].place.data.name,
  )
  const number = document.createElement('span')
  number.textContent = label(props.items, index)
  div.appendChild(number)
  div.onclick = (e) => {
    e.stopPropagation()
    pick(index)
  }
  markers[index] = div
  return div
}
const path = points.value.map((p) => p.pos)
const other = props.comparison.flatMap((s, i) =>
  hasPoint(s)
    ? [{ pos: point(s), label: label(props.comparison, i), title: s.place.data.name }]
    : [],
)
const separate = other.filter(
  (p, i) =>
    (p.label !== 'H' || i === 0) && !path.some((t) => t.lat === p.pos.lat && t.lng === p.pos.lng),
)
const alt = other.map((p) => p.pos)
const both = path.concat(alt)
function fit() {
  if (!host.value?.clientWidth || !both.length) return
  if (map) {
    map.invalidateSize({ pan: false, animate: false })
    if (both.length > 1)
      map.fitBounds(L.latLngBounds(both), {
        paddingTopLeft: [46, 200],
        paddingBottomRight: [46, 135],
        maxZoom: 15,
        animate: false,
      })
    else map.setView(both[0], 15)
  } else if (gm) {
    const bounds = new google.maps.LatLngBounds()
    both.forEach((p) => bounds.extend(p))
    if (both.length > 1) gm.fitBounds(bounds, { top: 200, left: 46, right: 46, bottom: 125 })
    else gm.setCenter(both[0])
  }
  requestAnimationFrame(position)
}
function leaflet() {
  if (!host.value) return
  map = L.map(host.value, { zoomControl: false, zoomSnap: 0.1, attributionControl: true }).setView(
    path[0] || [34.69, 135.51],
    13,
  )
  L.control.zoom({ position: 'bottomright' }).addTo(map)
  const tiles = L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
    maxZoom: 19,
    attribution: '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
  }).addTo(map)
  let loaded = false
  tiles.on('tileload', () => {
    loaded = true
    failed.value = false
  })
  tiles.on('tileerror', () => {
    if (!loaded) failed.value = true
  })
  fit()
  if (alt.length) {
    L.polyline(alt, { color: '#e66008', weight: 6, dashArray: '8 8' }).addTo(map)
    for (const { pos, label, title } of separate)
      L.marker(pos, {
        title,
        icon: L.divIcon({
          className: 'compare-pin',
          html: label,
          iconSize: [24, 24],
          iconAnchor: [12, 0],
        }),
      }).addTo(map)
  }
  route = L.polyline(path, { color: '#1658ff', weight: 4, opacity: 0.93 }).addTo(map)
  for (const { pos, index } of visiblePins.value) {
    const icon = L.divIcon({
      className: 'pin-container',
      html: pin(index),
      iconSize: [36, 44],
      iconAnchor: [18, 44],
    })
    L.marker(pos, { icon, keyboard: false, interactive: false }).addTo(map)
  }
  map.on('move zoom resize zoomend moveend', position)
  resize = new ResizeObserver(fit)
  resize.observe(host.value)
  highlight()
}
async function googleMap() {
  if (!window.google?.maps) {
    await new Promise<void>((resolve, reject) => {
      const script = document.createElement('script')
      script.src =
        'https://maps.googleapis.com/maps/api/js?v=weekly&libraries=marker&key=' +
        encodeURIComponent(props.googleKey)
      script.onload = () => resolve()
      script.onerror = () => reject()
      document.head.appendChild(script)
    })
  }
  if (!host.value) return
  gm = new google.maps.Map(host.value, {
    mapId: 'DEMO_MAP_ID',
    center: path[0] || { lat: 34.69, lng: 135.51 },
    zoom: 13,
    disableDefaultUI: true,
    zoomControl: true,
  })
  const bounds = new google.maps.LatLngBounds()
  for (const { pos, index } of visiblePins.value) {
    bounds.extend(pos)
    const marker = new google.maps.marker.AdvancedMarkerElement({ position: pos, map: gm })
    marker.append(pin(index))
  }
  if (both.length > 1) gm.fitBounds(bounds, { top: 170, left: 45, right: 45, bottom: 115 })
  if (alt.length) {
    new google.maps.Polyline({
      map: gm,
      path: alt,
      strokeOpacity: 0,
      icons: [
        {
          icon: { path: 'M 0,-1 0,1', strokeOpacity: 1, strokeColor: '#e66008', scale: 4 },
          offset: '0',
          repeat: '16px',
        },
      ],
    })
    for (const { pos, label, title } of separate) {
      const el = document.createElement('div')
      el.className = 'compare-pin'
      el.textContent = label
      el.style.transform = 'translateY(100%)'
      new google.maps.marker.AdvancedMarkerElement({ position: pos, title, map: gm }).append(el)
    }
    fit()
  }
  gline = new google.maps.Polyline({ map: gm, path, strokeColor: '#1658ff', strokeWeight: 4 })
  resize = new ResizeObserver(fit)
  resize.observe(host.value)
  gm.addListener('bounds_changed', position)
  gm.addListener('idle', position)
  highlight()
}
let controller: AbortController | undefined
async function roads() {
  if (road.value) {
    fit()
    route?.setLatLngs(path)
    gline?.setPath(path)
    road.value = false
    status.value = ''
    return
  }
  routing.value = true
  try {
    if (gm) {
      const { Route: RouteClass } = (await google.maps.importLibrary(
        'routes',
      )) as google.maps.RoutesLibrary
      const result = await RouteClass.computeRoutes({
        origin: path[0],
        destination: path.at(-1)!,
        intermediates: path.slice(1, -1).map((location) => ({ location })),
        travelMode: 'DRIVING',
        fields: ['path', 'distanceMeters'],
      })
      if (!result.routes?.[0]?.path) throw Error()
      gline?.setPath(result.routes[0].path)
      const bounds = new google.maps.LatLngBounds()
      result.routes[0].path.forEach((p) => bounds.extend(p))
      gm.fitBounds(bounds, { top: 200, left: 42, right: 42, bottom: 135 })
      status.value = ((result.routes[0].distanceMeters || 0) / 1000).toFixed(1) + ' km'
    } else {
      controller = new AbortController()
      const res = await fetch(
        'https://router.project-osrm.org/route/v1/driving/' +
          path.map((p) => p.lng + ',' + p.lat).join(';') +
          '?overview=full&geometries=geojson',
        { signal: controller.signal },
      )
      if (!res.ok) throw Error()
      const data = await res.json()
      const result = data.routes[0]
      route?.setLatLngs(result.geometry.coordinates.map(([lng, lat]: number[]) => [lat, lng]))
      if (route)
        map?.fitBounds(route.getBounds(), {
          paddingTopLeft: [42, 200],
          paddingBottomRight: [42, 135],
        })
      status.value = (result.distance / 1000).toFixed(1) + ' km · OSRM'
    }
    road.value = true
  } catch {
    status.value = '道路查詢失敗，顯示站點連線'
  } finally {
    routing.value = false
  }
}
watch(() => props.active, highlight)
onMounted(async () => {
  if (props.googleKey) {
    try {
      await googleMap()
      return
    } catch {
      status.value = 'Google 地圖載入失敗，改用開放地圖'
    }
  }
  leaflet()
})
onBeforeUnmount(() => {
  controller?.abort()
  resize?.disconnect()
  map?.remove()
  if (gm) google.maps.event.clearInstanceListeners(gm)
})
</script>
<template>
  <div class="route-map">
    <div ref="host" class="absolute inset-0"></div>
    <div class="map-find">
      <div class="flex items-center px-4 gap-2">
        <Search /><input
          v-model="query"
          aria-label="搜尋地點"
          placeholder="搜尋地點"
          type="search"
          @keydown.enter="matches[0] && pick(matches[0].index)"
        />
      </div>
      <div v-if="query" class="grid max-h-60 overflow-auto">
        <button v-for="m in matches" :key="m.index" @click="pick(m.index)">
          {{ label(items, m.index) }}. {{ m.stop.place.data.name }}</button
        ><RouterLink :to="{ path: '/places', query: { keyword: query } }" class="btn"
          >搜尋全部景點</RouterLink
        >
      </div>
    </div>
    <div
      v-if="selected && hasPoint(selected) && card.y > 0"
      class="pin-card"
      :class="{ below: card.y < 190 }"
      :style="{
        '--arrow': card.arrow + 'px',
        left: card.x + 'px',
        top: (card.y < 190 ? card.y + 56 : card.y - 119) + 'px',
      }"
    >
      <img v-if="photo(selected.place)" :src="photo(selected.place)" alt="" />
      <RouterLink :to="'/places/' + selected.place.id" class="min-w-0 grow"
        ><b class="block truncate">{{ selected.place.data.name }}</b
        ><span>{{ time(selected) }}</span></RouterLink
      >
      <slot /><a
        :href="navigation([selected])"
        target="_blank"
        rel="noopener"
        aria-label="導航至這一站"
        ><Navigation
      /></a>
    </div>

    <div class="map-actions">
      <button v-if="points.length" class="overview" @click="fit">全覽</button>
      <p v-if="failed">底圖暫時無法載入</p>
      <p v-if="items.length !== points.length">
        有 {{ items.length - points.length }} 站未設定座標，已略過
      </p>
      <p v-if="status">{{ status }}</p>
      <div class="flex gap-2 flex-wrap">
        <button
          v-if="path.length > 1"
          :disabled="routing"
          @click="roads"
          title="將站點座標交由路線服務計算"
        >
          <Route />{{ routing ? '查詢中…' : road ? '顯示連線' : '開車路線' }}
        </button>
        <a v-if="items.length" class="btn" :href="navigation(items)" target="_blank" rel="noopener"
          ><MapPin />Google Maps</a
        >
      </div>
    </div>
  </div>
</template>
