
// NFR-01: POST /api/cycles/find має завершуватися менш ніж за 5000 мс.

import http from 'k6/http';
import { check, fail } from 'k6';

const BASE = __ENV.BASE_URL || 'http://localhost:5254';
const CALLSIGN = __ENV.CALLSIGN;
const PASSWORD = __ENV.PASSWORD;

export const options = {
  vus: 1,
  iterations: 1,
  thresholds: {
    'http_req_duration{name:cycle_search}': ['p(95)<5000'],
  },
};

export function setup() {
  if (!CALLSIGN || !PASSWORD) {
    fail('Set CALLSIGN and PASSWORD environment variables.');
  }

  const response = http.post(
    `${BASE}/api/auth/login`,
    JSON.stringify({ callsign: CALLSIGN, password: PASSWORD }),
    { headers: { 'Content-Type': 'application/json' } }
  );

  if (response.status !== 200) {
    fail(`Login failed: HTTP ${response.status}. Check credentials and BASE_URL.`);
  }

  const token = response.json('token');
  if (!token) {
    fail('Login response does not contain JWT token.');
  }

  return { token };
}

export default function (data) {
  const response = http.post(
    `${BASE}/api/cycles/find`,
    null,
    {
      headers: { Authorization: `Bearer ${data.token}` },
      tags: { name: 'cycle_search' },
    }
  );

  check(response, {
    'cycle search returns 200': (r) => r.status === 200,
  });
}
