# Goal and scope
Deliver a session-owned AOI classifier with explicit radii/metric, hysteresis on both boundaries, synchronous position writes and dirty de-duplication, active-slot full scans on observer/config change, generation-validated registration and channel-batched changes.
- Kernel: test register, move, transitions, stale batch + reused slot, invalid ranges, center movement and two axes.
- Separate integration: authoritative Entity pose commit and lifetime, FxPlayer admission/borrow-epoch/reentry, preview resource policy.
- Existing FX behaviour, scenes, provider and packages untouched. No thresholds are defaults. No Unity project created.
