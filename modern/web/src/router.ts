import { createRouter, createWebHistory } from 'vue-router'
import { useAuthStore } from './stores/auth'
import LoginView from './views/LoginView.vue'
import OrdersView from './views/OrdersView.vue'
import ProductsView from './views/ProductsView.vue'

declare module 'vue-router' {
  interface RouteMeta {
    title: string
    public?: boolean
    adminOnly?: boolean
  }
}

const id = (value: unknown) => Number(value)

export const router = createRouter({
  history: createWebHistory(),
  scrollBehavior: (_to, _from, savedPosition) => savedPosition ?? { top: 0 },
  routes: [
    { path: '/', redirect: '/products' },
    { path: '/login', name: 'login', component: LoginView, meta: { title: 'Log in', public: true } },
    { path: '/products', name: 'products', component: ProductsView, meta: { title: 'Products' } },
    {
      path: '/products/new',
      name: 'product-new',
      component: () => import('./views/ProductFormView.vue'),
      meta: { title: 'Add product', adminOnly: true },
    },
    {
      path: '/products/:id(\\d+)/edit',
      name: 'product-edit',
      component: () => import('./views/ProductFormView.vue'),
      props: (route) => ({ id: id(route.params.id) }),
      meta: { title: 'Edit product', adminOnly: true },
    },
    { path: '/orders', name: 'orders', component: OrdersView, meta: { title: 'Orders' } },
    {
      path: '/orders/new',
      name: 'order-new',
      component: () => import('./views/OrderCreateView.vue'),
      meta: { title: 'New order' },
    },
    {
      path: '/orders/:id(\\d+)',
      name: 'order',
      component: () => import('./views/OrderDetailView.vue'),
      props: (route) => ({ id: id(route.params.id) }),
      meta: { title: 'Order' },
    },
    {
      path: '/access-denied',
      name: 'access-denied',
      component: () => import('./views/MessageView.vue'),
      props: { title: 'Access denied', text: 'Your account does not have permission to open this page.' },
      meta: { title: 'Access denied' },
    },
    {
      path: '/:path(.*)*',
      name: 'not-found',
      component: () => import('./views/MessageView.vue'),
      props: { title: 'Page not found', text: 'The address may be wrong or the page may have moved.' },
      meta: { title: 'Page not found', public: true },
    },
  ],
})

// This only decides what to show. The API checks every request itself.
router.beforeEach(async (to) => {
  const auth = useAuthStore()
  await auth.ensureLoaded()
  if (auth.loadError) return true
  if (!to.meta.public && !auth.user) {
    return { name: 'login', query: to.fullPath === '/products' ? {} : { redirect: to.fullPath } }
  }
  if (to.meta.adminOnly && !auth.isAdmin) return { name: 'access-denied' }
  if (to.name === 'login' && auth.user) return { name: 'products' }
  return true
})

router.afterEach((to) => {
  document.title = `${to.meta.title} - Stock Orders`
})
