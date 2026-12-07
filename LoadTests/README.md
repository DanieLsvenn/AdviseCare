# Load tests

`normal-load.js` is the k6 script for the performance targets in SRS 4.2.3
(50 signed-in users, one request every 10 seconds each, 10 minutes, p95 of each request type within 3 seconds).

It has **not been run yet**, so the SRS targets are still unverified. To record a result:

1. Install k6 (https://grafana.com/docs/k6/latest/set-up/install-k6/).
2. Pick an advisor account, one of its cases and that case's student (the student needs consent for the
   case's purpose and at least 10 imports of history for the as-of benchmark).
3. Run against the deployed API (MonsterASP), from a client in Vietnam:

   ```
   k6 run -e BASE_URL=https://<api-host>/api -e USERNAME=<advisor> -e PASSWORD=<password> \
          -e CASE_ID=<case id> -e STUDENT_ID=<student id> normal-load.js
   ```

   Add `-e DURATION=1m` for a quick smoke run.
4. Copy the p95 per request type (`login`, `caseList`, `caseDetail`, `studentDataAsOf`), the date, the dataset
   and the client location into the test report. `summary.json` holds the full numbers.

Do not commit real passwords; pass them on the command line or through environment variables.
