import { createRouter, createWebHistory } from 'vue-router'
import { useAuth } from '@/features/auth/stores/authStore'
import { message } from '@/shared/api/http'
import List from '@/features/places/views/PlaceListView.vue'
import Auth from '@/features/auth/views/LoginView.vue'
const edit = () => import('@/features/places/views/PlaceEditView.vue')
const admin = () => import('@/features/admin/views/AdminView.vue')
const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/join', component: () => import('@/features/itinerary/views/JoinView.vue') },
    {
      path: '/',
      alias: '/itinerary',
      component: () => import('@/features/itinerary/views/ItineraryView.vue'),
    },
    { path: '/places', component: List },
    { path: '/places/:id', component: List },
    { path: '/login', component: Auth },
    {
      path: '/account/profile',
      component: () => import('@/features/auth/views/ProfileView.vue'),
      meta: { login: true },
    },
    { path: '/account/password', component: Auth, meta: { login: true } },
    { path: '/places/new', component: edit, meta: { login: true } },
    { path: '/places/:id/edit', component: edit, meta: { login: true } },
    { path: '/admin/users', component: admin, meta: { admin: true } },
    { path: '/admin/history', component: admin, meta: { admin: true } },
    { path: '/:pathMatch(.*)*', redirect: '/' },
  ],
})
router.beforeEach(async (to) => {
  message.value = ''
  const auth = useAuth()
  if (!auth.ready)
    try {
      await auth.refresh()
    } catch {
      return to.path === '/login' || '/login'
    }
  if (auth.user?.mustChangePassword && to.path != '/account/password') return '/account/password'
  if ((to.meta.login || to.meta.admin) && !auth.user) return '/login'
  if (to.meta.admin && !auth.user?.isAdmin) return '/'
})
export default router
