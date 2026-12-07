// AdviseCare normal-load test (SRS 4.2.3). Run with k6 (https://k6.io):
//   k6 run -e BASE_URL=https://<api-host>/api -e USERNAME=academicadvisor -e PASSWORD=<password> \
//          -e CASE_ID=<a case of that advisor> -e STUDENT_ID=<the case's student> normal-load.js
// Profile: 50 signed-in users at the same time, each sending one request every 10 seconds, for 10 minutes.
// Each user signs in once, then cycles through: case list, case detail, student data as-of (UC-32 point-in-time query).
// The 95th percentile per request type is printed at the end and written to summary.json; copy it into the test report.
import http from 'k6/http';
import { check, sleep } from 'k6';

const BASE_URL = __ENV.BASE_URL;
const USERNAME = __ENV.USERNAME || 'academicadvisor';
const PASSWORD = __ENV.PASSWORD;
const CASE_ID = __ENV.CASE_ID;
const STUDENT_ID = __ENV.STUDENT_ID;
const AS_OF_DATE = __ENV.AS_OF_DATE || new Date().toISOString().slice(0, 10);

export const options = {
  scenarios: {
    normal_load: { executor: 'constant-vus', vus: 50, duration: __ENV.DURATION || '10m' },
  },
  // SRS 4.2.3: common requests within 3 seconds at the 95th percentile
  thresholds: {
    'http_req_duration{name:login}': ['p(95)<3000'],
    'http_req_duration{name:caseList}': ['p(95)<3000'],
    'http_req_duration{name:caseDetail}': ['p(95)<3000'],
    'http_req_duration{name:studentDataAsOf}': ['p(95)<3000'],
    http_req_failed: ['rate<0.01'],
  },
  summaryTrendStats: ['avg', 'med', 'p(90)', 'p(95)', 'max'],
};

export function setup() {
  if (!BASE_URL || !PASSWORD) throw new Error('Set BASE_URL and PASSWORD (and CASE_ID, STUDENT_ID for the detail and as-of requests).');
}

let token = null;

function signIn() {
  const res = http.post(`${BASE_URL}/Auth/login`,
    JSON.stringify({ identifier: USERNAME, password: PASSWORD, deviceInfo: `k6 VU ${__VU}` }),
    { headers: { 'Content-Type': 'application/json' }, tags: { name: 'login' } });
  check(res, { 'login 200': (r) => r.status === 200 });
  token = res.status === 200 ? res.json('token') : null;
}

export default function () {
  if (!token) { signIn(); sleep(10); return; }
  const auth = { headers: { Authorization: `Bearer ${token}` } };
  const step = __ITER % 3;
  let res;
  if (step === 0 || !CASE_ID) {
    res = http.get(`${BASE_URL}/Cases/assigned?page=1&pageSize=20`, { ...auth, tags: { name: 'caseList' } });
  } else if (step === 1 || !STUDENT_ID) {
    res = http.get(`${BASE_URL}/Cases/${CASE_ID}`, { ...auth, tags: { name: 'caseDetail' } });
  } else {
    res = http.get(`${BASE_URL}/StudentData/students/${STUDENT_ID}/as-of?caseId=${CASE_ID}&date=${AS_OF_DATE}`,
      { ...auth, tags: { name: 'studentDataAsOf' } });
  }
  check(res, { 'status 200': (r) => r.status === 200 });
  if (res.status === 401) token = null;
  sleep(10);
}

export function handleSummary(data) {
  return { 'summary.json': JSON.stringify(data, null, 2) };
}
