// Load test of the PocketAdvisor API (README section 10, Documentation/RELIABILITY.md).
//
// The measurement contract, so two runs can be compared:
//   - What: the read path of a signed-in user. One iteration is GET /api/accounts (balances
//     aggregated in SQL) followed by GET /api/categories, so one iteration is two HTTP requests.
//   - How much: an open model (constant-arrival-rate). Iterations start at RATE per second
//     whether or not the earlier ones have finished, so a slow API is not hidden by fewer requests
//     (in a closed model the load drops exactly when the service slows down). If k6 runs out of
//     VUs, the iterations it could not start are counted in dropped_iterations, and a run that
//     did not deliver the planned load fails.
//   - Pass or fail (the baseline and release profiles): the SLOs of Documentation/OBSERVABILITY.md
//     5, applied to the run. Availability: at most 0.5% failed requests. Latency: p99 at most
//     500 ms over ALL requests, not only the successful ones, so a run where requests fail fast
//     cannot look faster. Measured at the client, so it includes the network and the NodePort,
//     which makes it stricter than the SLI measured in the API.
//   - Timeout: 5 s per request. A request that hangs (the failure mode of the incident in
//     Documentation/postmortems/) counts as failed instead of stretching the run.
//
// Profiles (PROFILE):
//   baseline   - the reference run, gated by the thresholds.
//   release    - the same thresholds while a new version rolls out and is rolled back. The
//                durable control of the rollout incident: a release must not fail requests.
//   experiment - no thresholds. For failure injection, where errors are expected and the point is
//                to measure them. The recovery afterwards is shown by a new baseline run.
//
// Environment: BASE_URL (default http://localhost:5300, dev of the Kind cluster), RATE (iterations
// per second, default 10), DURATION (default 60s), PROFILE (default baseline), EMAIL and PASSWORD
// (default: the demo admin of dev, whose credentials are public), RESULTS (the path prefix of the
// summary files, default load-results/<profile>).
import http from 'k6/http';
import { check, fail } from 'k6';

const BASE_URL = (__ENV.BASE_URL || 'http://localhost:5300').replace(/\/+$/, '');
const PROFILE = __ENV.PROFILE || 'baseline';
const RATE = Number(__ENV.RATE || 10);
const DURATION = __ENV.DURATION || '60s';
const RESULTS = __ENV.RESULTS || `load-results/${PROFILE}`;
const REQUEST_TIMEOUT = '5s';

const PROFILES = ['baseline', 'release', 'experiment'];
if (!PROFILES.includes(PROFILE)) {
  throw new Error(`Unknown PROFILE '${PROFILE}'. Known: ${PROFILES.join(', ')}.`);
}
if (!(RATE > 0)) {
  throw new Error(`RATE must be a positive number, not '${__ENV.RATE}'.`);
}

// The SLOs as thresholds. dropped_iterations: the planned load was really delivered.
// checks: the answers were not only fast but also right (status and content).
const SLO_THRESHOLDS = {
  http_req_failed: ['rate<0.005'],
  http_req_duration: ['p(99)<500'],
  dropped_iterations: ['count<1'],
  checks: ['rate>0.995'],
};

export const options = {
  scenarios: {
    read_path: {
      executor: 'constant-arrival-rate',
      rate: RATE,
      timeUnit: '1s',
      duration: DURATION,
      // Enough VUs for RATE iterations of up to two 5 s timeouts each, so even a hanging API is
      // measured as failed requests and not as dropped iterations.
      preAllocatedVUs: Math.ceil(RATE * 2),
      maxVUs: Math.ceil(RATE * 10),
    },
  },
  thresholds: PROFILE === 'experiment' ? {} : SLO_THRESHOLDS,
  summaryTrendStats: ['avg', 'min', 'med', 'p(95)', 'p(99)', 'max'],
  // The login of setup() is not part of the measured read path.
  setupTimeout: '30s',
  tags: { profile: PROFILE },
};

// One login per run. The authentication endpoints allow 5 requests per minute and IP, so a login
// per iteration would measure the rate limiter, not the read path.
export function setup() {
  const response = http.post(
    `${BASE_URL}/api/sessions/login`,
    JSON.stringify({
      email: __ENV.EMAIL || 'admin@pocketadvisor.dev',
      password: __ENV.PASSWORD || 'Admin12!',
    }),
    { headers: { 'Content-Type': 'application/json' }, timeout: REQUEST_TIMEOUT, tags: { name: 'login' } },
  );
  if (response.status !== 201) {
    fail(`The login to ${BASE_URL} answered ${response.status}, expected 201.`);
  }
  const token = response.json('jsonWebToken');
  if (!token) {
    fail('The login answered without a token.');
  }
  return { token };
}

function getList(path, name, token) {
  const response = http.get(`${BASE_URL}${path}`, {
    headers: { Authorization: `Bearer ${token}` },
    timeout: REQUEST_TIMEOUT,
    tags: { name },
  });
  check(response, {
    [`${name}: status 200`]: (r) => r.status === 200,
    [`${name}: a JSON list`]: (r) => {
      try {
        return Array.isArray(r.json());
      } catch (_) {
        return false;
      }
    },
  });
}

export default function (data) {
  getList('/api/accounts', 'GET /api/accounts', data.token);
  getList('/api/categories', 'GET /api/categories', data.token);
}

// The summary as JSON (for the CI artifact) and as Markdown (for the job summary).
function value(data, metric, stat) {
  const entry = data.metrics[metric];
  return entry && entry.values && entry.values[stat] !== undefined ? entry.values[stat] : null;
}

function format(number, digits, unit) {
  return number === null ? 'n/a' : `${number.toFixed(digits)}${unit || ''}`;
}

function thresholdRows(data) {
  const rows = [];
  for (const [metric, entry] of Object.entries(data.metrics)) {
    for (const [expression, result] of Object.entries(entry.thresholds || {})) {
      rows.push(`| \`${metric}\` | \`${expression}\` | ${result.ok ? 'passed' : '**FAILED**'} |`);
    }
  }
  return rows;
}

export function handleSummary(data) {
  const requests = value(data, 'http_reqs', 'count');
  const failedRate = value(data, 'http_req_failed', 'rate');
  const failed = requests === null || failedRate === null ? null : Math.round(requests * failedRate);
  const thresholds = thresholdRows(data);
  const markdown = [
    `### Load test: ${PROFILE}`,
    '',
    `Target ${BASE_URL}, ${RATE} iterations/s (2 requests each) for ${DURATION}, request timeout ${REQUEST_TIMEOUT}.`,
    '',
    '| Measure | Value |',
    '|---|---|',
    `| Iterations started | ${format(value(data, 'iterations', 'count'), 0)} |`,
    `| Iterations dropped (load not delivered) | ${format(value(data, 'dropped_iterations', 'count') || 0, 0)} |`,
    `| HTTP requests | ${format(requests, 0)} |`,
    `| Failed requests | ${failed === null ? 'n/a' : failed} (${format(failedRate === null ? null : failedRate * 100, 2, '%')}) |`,
    `| Duration p95 / p99 / max | ${format(value(data, 'http_req_duration', 'p(95)'), 1, ' ms')} / ${format(value(data, 'http_req_duration', 'p(99)'), 1, ' ms')} / ${format(value(data, 'http_req_duration', 'max'), 1, ' ms')} |`,
    `| Checks passed | ${format(value(data, 'checks', 'rate') === null ? null : value(data, 'checks', 'rate') * 100, 2, '%')} |`,
    '',
    thresholds.length > 0
      ? ['| Metric | Threshold | Result |', '|---|---|---|', ...thresholds].join('\n')
      : 'No thresholds: an experiment run measures, it does not pass or fail.',
    '',
  ].join('\n');
  return {
    stdout: `${markdown}\n`,
    [`${RESULTS}.json`]: JSON.stringify(data, null, 2),
    [`${RESULTS}.md`]: markdown,
  };
}
