# System test on the Dev VM — 8 Dec 2026

- Script: `tests/system/e2e_disruption_notification.sh --fault`
- Where: `metro-dev` (10.17.0.231), run by Filippo over SSH at 18:32 UTC
- Deployed version: API and notifications `48e339d82679c9aa1d9e4afa8e629dad09affa1b` (CD-Dev run #8)
- Scenarios: `SUB-S1` (disruption → notification across the application boundary, `NFR-PERF-02` < 60 s), `SUB-S3` / `NFR-AV-01` (notification service down, recovery), `FR-SUB-06` / `NFR-REL-02` (one notification per event)

Output (verbatim):

```text
== Both components are up
  PASS API Healthy (48e339d82679c9aa1d9e4afa8e629dad09affa1b)
  PASS Notifications Healthy (48e339d82679c9aa1d9e4afa8e629dad09affa1b)

== Test data (staff)
  PASS staff login
  PASS line 3e2b726e-ab18-485b-9157-52faee7b4c23 with 2 stops

== Passenger subscribes to the line (notification service)
  PASS passenger registered and logged in
  PASS subscription created (HTTP 201)

== SUB-S1: staff cancels the line -> passenger gets one notification (< 60s)
  PASS disruption created (HTTP 201, X-Correlation-Id e2e-1796754760-1)
  PASS notification with correlation id e2e-1796754760-1 after ~2s

== SUB-S3 / NFR-AV-01: notification service down
  PASS stopped metro-dev-notifications
  PASS consultation still works (GET /api/v1/lines 200)
  PASS disruption accepted while notifications is down (HTTP 201)

== Recovery: restart -> the waiting event is delivered
  PASS started metro-dev-notifications
  PASS event from the outage delivered ~2s after restart

== FR-SUB-06 / NFR-REL-02: exactly one notification per event
  PASS e2e-1796754760-1 -> 1 notification
  PASS e2e-1796754760-2 -> 1 notification

Result: 15 passed, 0 failed (run 1796754760)
```

The correlation id sent by the staff request (`X-Correlation-Id`) arrives unchanged on the passenger's notification, so one action can be followed from the core API through RabbitMQ to the notification service (`NFR-OBS-02`).
