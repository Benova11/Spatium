"""Prints a player smoke run's smoke.json (S6 T7): pass/fail, hashes, the display, the frame cost per stretch. Usage: smoke-report.py smoke.json"""
import json
import sys

r = json.load(open(sys.argv[1]))
verdict = "PASS" if r["passed"] else "FAIL - " + str(r["failure"])
print(f"smoke: {verdict}; last step '{r['last_step']}', sim t {r['sim_time_s']}, orbit {r['orbit']}")
print(f"hash at save {r['hash_at_save']}  after load {r['hash_after_load']}  match {r['hash_match']}  (flown on: {r['hash_flown_on']})")
d = r["display"]
print(f"display {d['width']}x{d['height']} fullscreen {d['fullscreen']} {d['refreshHz']} Hz vSync {d['vSyncCount']} (quality level's {d.get('qualityVSyncCount')}; "
      f"off in the measured stretches: {r.get('vsync_off_in_stretches')}) "
      f"quality {d['qualityLevel']} {d['gpu']} {d['graphicsApi']} batchmode {d['batchMode']}")
for step in r["steps"]:
    print(f"  step {step['step']}  wall {step['wall_s']} s  sim {step['sim_s']}")
print(f"{'stretch':<8} {'frames':>6} {'mean ms':>8} {'p95 ms':>8} {'p99 ms':>8} {'max ms':>8}")


def f(v):
    return f"{v:8.2f}" if v is not None else "     n/a"


for name, s in r["frames"].items():
    print(f"{name:<8} {s['frames']:>6} {f(s['mean_ms'])} {f(s['p95_ms'])} {f(s['p99_ms'])} {f(s['max_ms'])}")
