// One k6 run: one application, one scenario. Started by scripts/benchmark.ps1.
import http from 'k6/http'
import { check } from 'k6'
import { Counter, Trend } from 'k6/metrics'

const { APP, SCENARIO, BASE_URL, USER_PASSWORD, OUT } = __ENV
const VUS = Number(__ENV.VUS)
const SECONDS = Number(__ENV.SECONDS)

// Custom metrics leave out the sign-in requests made by setup().
const duration = new Trend('page_duration', true)
const size = new Trend('page_size')
const requests = new Counter('page_requests')
const failures = new Counter('page_failures')

export const options = {
  vus: VUS,
  duration: `${SECONDS}s`,
  summaryTrendStats: ['med', 'p(95)', 'avg', 'min', 'max'],
}

const terms = ['hammer', 'valve', 'M15', 'HT-0', 'precision', 'cable tie', 'EL-02', 'folding tool', 'bracket', 'zzz-none']

// Both applications get the same sequence of pages and search terms. The main scenarios stay on the first
// ten pages, like most visitors. The "any-page" scenarios jump around the whole list.
const scenarios = {
  products: (n) => `products?page=${1 + (n % 10)}`,
  search: (n) => `products?search=${encodeURIComponent(terms[n % terms.length])}`,
  orders: (n) => `orders?page=${1 + (n % 10)}`,
  'products-any-page': (n) => `products?page=${1 + ((n * 37) % 300)}`,
  'orders-any-page': (n) => `orders?page=${1 + ((n * 37) % 1250)}`,
}

const isExpectedPage = {
  legacy: (body) => body.includes('records, page') || body.includes('No products found.'),
  modern: (body) => body.startsWith('{"items":['),
}

export function setup() {
  let response
  if (APP === 'legacy') {
    const form = http.get(`${BASE_URL}/Account/Login`)
    const token = form.html().find('input[name=__RequestVerificationToken]').attr('value')
    response = http.post(
      `${BASE_URL}/Account/Login`,
      { __RequestVerificationToken: token, UserName: 'staff', Password: USER_PASSWORD },
      { redirects: 0 },
    )
  } else {
    const token = http.get(`${BASE_URL}/api/auth/csrf`).json('token')
    response = http.post(`${BASE_URL}/api/auth/login`, JSON.stringify({ userName: 'staff', password: USER_PASSWORD }), {
      headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
    })
  }
  const cookie = response.cookies['StockOrders.Auth']
  if (!cookie) throw new Error(`Sign-in to ${APP} failed with status ${response.status}`)
  return `StockOrders.Auth=${cookie[0].value}`
}

export default function (cookie) {
  // Users start at different points of the same sequence.
  const path = scenarios[SCENARIO](__ITER + (__VU - 1) * 101)
  const response = http.get(`${BASE_URL}/${APP === 'legacy' ? '' : 'api/'}${path}`, {
    headers: { Cookie: cookie },
    redirects: 0,
  })
  duration.add(response.timings.duration)
  size.add(response.body.length)
  requests.add(1)
  if (!check(response, { 'expected page': (r) => r.status === 200 && isExpectedPage[APP](r.body) })) failures.add(1)
}

export function handleSummary({ metrics }) {
  const time = metrics.page_duration.values
  const result = {
    app: APP,
    scenario: SCENARIO,
    users: VUS,
    seconds: SECONDS,
    requests: metrics.page_requests.values.count,
    failures: metrics.page_failures ? metrics.page_failures.values.count : 0,
    requestsPerSecond: metrics.page_requests.values.count / SECONDS,
    medianMs: time.med,
    p95Ms: time['p(95)'],
    maxMs: time.max,
    averageBytes: metrics.page_size.values.avg,
  }
  return { [OUT]: JSON.stringify(result) }
}
