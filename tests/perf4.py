"""Windows x64 VST regression. Run from the project root with Python -B.

Timed calls include the ctypes boundary, excluding Python signal generation,
parameter writes and validation. No real-time scheduling or audio device is used.
"""
import argparse
import ctypes as c
import hashlib
import json
import os
from pathlib import Path
import shutil
import struct
import subprocess
import sys
import tempfile
import time

import numpy as np
from bench import Host, P, preset

ROOT = Path(__file__).resolve().parents[1]
STAGED = Path("work") / "Xingren Live+ G4" / "XingrenG4.dll"
TICK = time.perf_counter_ns


def require(ok, *details):
    if not ok:
        raise AssertionError(details)


def read_i(page, pos):
    return struct.unpack_from("<i", page, pos)[0]


class Telemetry4:
    """Read only after the callback returns, outside the timed call."""
    def __init__(self, gen):
        self.gen = gen
        self.samples = 0
        self.peaks = [0.] * 5

    def sample(self, page):
        failures = struct.unpack_from("<I", page, 4028)[0]
        values = struct.unpack_from("<5f", page, 4032)
        require(failures == 0, "G4 inference failures at 4028", failures)
        require(np.isfinite(values).all() and all(-1 <= v <= 1 for v in values),
                "invalid G4 guide at 4032", values)
        require(self.gen == 4 or not any(values), "stale G4 guide", self.gen, values)
        self.samples += 1
        self.peaks = [max(old, abs(v)) for old, v in zip(self.peaks, values)]
        self.failures, self.last = failures, values

    def report(self):
        require(self.samples > 0, "no G4 telemetry samples")
        return dict(inference_failures=self.failures, guide_samples=self.samples,
                    guide_peak_abs=self.peaks, guide_last=self.last)


class Memory(c.Structure):
    _fields_ = [("cb", c.c_uint), ("faults", c.c_uint)] + [
        (label, c.c_size_t) for label in
        "peakws ws peakpaged paged peaknonpaged nonpaged pagefile peakpagefile private".split()
    ]


def memory():
    m = Memory()
    m.cb = c.sizeof(m)
    require(c.windll.kernel32.K32GetProcessMemoryInfo(P(-1), c.byref(m), m.cb),
            "K32GetProcessMemoryInfo")
    return [m.ws, m.private]


def metrics(stamps, fs, frames, cpu_ns, samples):
    """stamps are raw wall nanoseconds. Each row has a constant frame count."""
    ms = np.asarray(stamps, dtype=np.float64) * 1e-6
    limit = frames * 1000.0 / fs
    seconds = len(ms) * frames / fs
    result = dict(callbacks=len(ms), fs=fs, frames=frames, audio_s=seconds, budget_ms=limit,
                  mean_ms=float(ms.mean()), worst_at_zero_based=int(ms.argmax()),
                  over_budget=int((ms > limit).sum()), over_half_budget=int((ms > limit*.5).sum()),
                  process_cpu_s=cpu_ns * 1e-9,
                  process_cpu_pct_one_core_at_realtime=cpu_ns * 1e-7 / seconds)
    for key, val in zip(("p50_ms", "p95_ms", "p99_ms", "p999_ms", "max_ms"),
                        np.percentile(ms, [50, 95, 99, 99.9, 100])):
        result[key] = float(val)
    top = np.argsort(ms)[-5:][::-1]
    result["top5_index_ms"] = [[int(j), float(ms[j])] for j in top]
    for key, data in zip(("working_set", "private"), zip(*samples)):
        result[key + "_bytes"] = dict(start=data[0], peak_sampled=max(data),
                                       end=data[-1], delta=data[-1] - data[0])
    return result


def signal(fs, n, seed=77):
    """Reproducible non-musical test tones plus independent channel noise."""
    t = np.arange(n, dtype=np.float64) / fs
    rng = np.random.default_rng(seed)
    a = .13*np.sin(t*384) + .08*np.sin(t*4110)
    b = .10*np.sin(t*394) + .05*np.cos(t*4524)
    z = np.stack((a, b), axis=1) + .025*rng.standard_normal((n, 2))
    return (z * (.23 + .19*np.sin(12*t))[:, None]).astype("f")


def report_row(row):
    print(("G{generation} {case:<15} {fs:6d}/{frames:<4d} {callbacks:6d} calls "
           "ms p50/95/99/99.9/max {p50_ms:.4f} {p95_ms:.4f} {p99_ms:.4f} "
           "{p999_ms:.4f} {max_ms:.4f} over {over_budget} of {budget_ms:.4f} ms "
           "CPU {process_cpu_pct_one_core_at_realtime:.2f}%").format(**row), flush=True)


def isolated(name, run):
    """Parent owns the test directory so Windows releases DLL/hive locks before cleanup."""
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--generation", type=int, choices=[3, 4])
    ap.add_argument("--quick", action="store_true", help="Short functional smoke test")
    ap.add_argument("--no-report", action="store_true", help="Do not save evidence")
    ap.add_argument("--strict", action="store_true", help="Fail on any wall deadline overrun")
    ap.add_argument("--worker", action="store_true", help=argparse.SUPPRESS)
    if name == "apo4":
        ap.add_argument("mode", choices=["normal", "long"], default="normal", nargs="?")
    args = ap.parse_args()
    require(c.sizeof(P) == 8 and sys.platform == "win32" and __debug__,
            "Use Windows x64 Python without -O")
    if not args.worker:
        with tempfile.TemporaryDirectory(prefix=name + "-", dir=ROOT / "work") as folder:
            staged = Path(folder) / STAGED
            staged.parent.mkdir(parents=True)
            shutil.copyfile(ROOT / "work/FrontRow3.dll", staged)
            cmd = [sys.executable, "-B", str(Path(sys.argv[0]).resolve()), *sys.argv[1:], "--worker"]
            result = subprocess.run(cmd, cwd=folder)
            report = Path(folder) / "report.json"
            if report.is_file() and not (args.no_report or args.quick or args.generation):
                target = ROOT / "evidence" / (name + ".json")
                target.parent.mkdir(exist_ok=True)
                shutil.copyfile(report, target)
                print("Saved", target)
            raise SystemExit(result.returncode)
    start = TICK()
    rows, checks = run(args)
    problems = []
    warnings = []
    for r in rows:
        label = (r["generation"], r["case"], r["fs"], r["frames"])
        if r["over_budget"]:
            warnings.append([*label, "wall deadline misses", r["over_budget"]])
        if r["p999_ms"] > r["budget_ms"] or (args.strict and r["over_budget"]):
            problems.append([*label, "deadline regression"])
        if r["private_bytes"]["delta"] > 8 * 1024**2:
            warnings.append([*label, "private memory growth above 8 MiB"])
    comparisons = []
    base = {(r["case"], r["fs"], r["frames"]): r for r in rows if r["generation"] == 3}
    for r in rows:
        key = (r["case"], r["fs"], r["frames"])
        if r["generation"] == 4 and key in base:
            old = base[key]
            ratios = {metric: r[metric]/old[metric] for metric in
                      ("mean_ms", "p50_ms", "p99_ms", "p999_ms", "process_cpu_s") if old[metric]}
            comparisons.append(dict(case=key[0], fs=key[1], frames=key[2],
                                    g4_over_g3=ratios, over_budget_change=r["over_budget"]-old["over_budget"]))
    out = dict(suite=name, duration_s=(TICK()-start)*1e-9, rows=rows, checks=checks, comparisons=comparisons,
               plugin_sha256=hashlib.sha256(STAGED.read_bytes()).hexdigest(),
               cpu=os.getenv("PROCESSOR_IDENTIFIER"), windows=list(sys.getwindowsversion()),
               python=sys.version, numpy=np.__version__, strict=args.strict,
               warnings=warnings, failures=problems,
               scope="Offline synthetic stereo, no device, no hardware latency or dropout measurement. "
                     "Wall timings include ctypes dispatch. CPU is process time for the host loop "
                     "per second of audio on one core. Memory includes Python and NumPy. "
                     "P99.9 above the block period fails. --strict fails on any late call.")
    Path("report.json").write_text(json.dumps(out, indent=2, allow_nan=False), encoding="utf8")
    print("Functional checks passed. Wall overruns:", sum(r["over_budget"] for r in rows),
          "warnings:", len(warnings), "failures:", len(problems), "elapsed s:", round(out["duration_s"], 2))
    if problems:
        print(problems)
        raise SystemExit(1)


def select(host, gen, params=preset, **scene):
    struct.pack_into("<if", host.map, 3768, gen, 1.)
    host.set(params, **scene)


def verify(host, fs, n, gen):
    """Separate first affected sample, host-declared latency and bypass fade duration."""
    impulse = np.zeros((fs // 8, 2), "f")
    impulse[0] = .15
    select(host, gen)
    wet = host.do(impulse, n)
    page = host.map
    require(read_i(page, 3776) == gen, "wrong model", gen, read_i(page, 3776))
    require(read_i(page, 92) == fs, "wrong sample rate")
    onset = [int(np.flatnonzero(np.abs(y) > 1e-8)[0]) for y in wet.T]
    require(onset == [15, 15] and np.isfinite(wet).all(), "wet delay", onset)
    x = signal(fs, fs//2)
    # Signed zeros distinguish bit-for-bit preservation from numeric equality.
    x[fs//5::37, 1] = -0.
    last = []
    for alias in (False, True):
        select(host, gen, [0, *preset[1:]])
        dry = host.do(x.copy(), n, alias=alias)
        diff = np.flatnonzero(np.any(dry.view("u4") != x.view("u4"), axis=1))
        exact_from = int(diff[-1]+1) if len(diff) else 0
        require(exact_from <= int(np.ceil(fs*.012))+1, "bypass ramp", exact_from, alias)
        last.append(exact_from)
        dry_pulse = host.do(impulse.copy(), n, alias=alias)
        require(dry_pulse.tobytes() == impulse.tobytes(), "dry impulse changed", alias)
        select(host, gen)
        restored = host.do(x.copy(), n, alias=alias)
        require(np.isfinite(restored).all() and np.abs(restored[-fs//5:]-x[-fs//5:]).max() > .001,
                "effect did not return", fs, n, alias)
    require(read_i(page, 336) > 0, "no inference", fs, n, gen)
    return dict(generation=gen, fs=fs, frames=n, onset_samples_lr=onset,
                wet_onset_ms=15000/fs, vst_declared_samples=c.c_int.from_address(host.e+80).value,
                dry_onset_samples=0, exact_dry_from_separate_inplace=last,
                wet_fingerprint=hashlib.sha256(restored.tobytes()).hexdigest())


def bank(fs, n, case):
    blocks = max(10, int(round(3*fs/n)))
    x = signal(fs, blocks*n)
    if case == "asymmetric":
        x = np.random.default_rng(392).uniform(-.998, .998, (blocks*n, 2)).astype("f")
    elif case == "gated":
        for i in range(0, blocks, 25):
            x[(i+1+(i//25*7)%12)*n:(i+25)*n] = 0
    elif case == "switch":
        # Repeated hard cuts between signals of different levels and stereo images.
        y = signal(fs, blocks*n, 228)
        for i in range(0, blocks, 50):
            sl = slice(i*n, (i+25)*n)
            x[sl] = 3*y[sl, ::-1]
            x[sl, 1] *= -1
    elif case == "silence":
        x.fill(0)
    return np.ascontiguousarray(x.reshape(-1, n, 2).transpose(0, 2, 1))


def pointers(a):
    return [(P*2)(block.ctypes.data, block.ctypes.data+block.strides[0]) for block in a]


def exercise(host, fs, n, gen, case, loops):
    page = host.map
    source = bank(fs, n, case)
    output = np.empty((min(512, loops), 2, n), "f")
    ip, op = pointers(source), pointers(output)
    select(host, gen, gains=[.32, 1.90]*8 if case == "asymmetric" else None)
    # Pre-touch all timing and output storage before starting the sampled region.
    stamps = np.zeros(loops, "i8")
    stamps.fill(-1)
    output.fill(np.nan)
    run, effect = host.run, host.e
    initial = read_i(page, 84)
    updates = read_i(page, 336)
    peak = 0.
    cpu = 0
    samples = [memory()]
    telemetry = Telemetry4(gen)
    p = preset.copy()
    resume_onset = None
    for start in range(0, loops, len(op)):
        length = min(loops-start, len(op))
        y = output[:length]
        y.fill(np.nan)
        t0 = time.process_time_ns()
        for i in range(length):
            j = start+i
            if case == "automation":
                p[1] = .25 + (j%9)*.24
                p[4] = .3 + (j%7)*.61
                p[8] = .4 + (j%5)*.37
                select(host, gen, p, bal=(j%11-5)*.07)
            a, b = ip[j % len(ip)], op[i]
            ts = TICK()
            run(effect, a, b, n)
            stamps[j] = TICK()-ts
            if case == "automation":
                require(read_i(page, 80) == host.gen, "missed setting", j)
        cpu += time.process_time_ns()-t0
        require(read_i(page, 80) == host.gen and read_i(page, 3776) == gen, "control ack", case)
        require(read_i(page, 84) == initial+start+length, "callback count", case)
        telemetry.sample(page)
        for pos, count in ((96, 7), (224, 28), (344, 20), (3780, 62)):
            require(np.isfinite(struct.unpack_from(f"<{count}f", page, pos)).all(),
                    "nonfinite telemetry", case, start, pos)
        require(np.isfinite(y).all(), "nonfinite samples", case, start)
        if case == "resume" and start == 0:
            resume_onset = [int(np.flatnonzero(np.abs(ch) > 1e-8)[0]) for ch in y[0]]
            require(resume_onset == [15, 15], "late or early restart", resume_onset)
        peak = max(peak, float(np.abs(y).max()))
        samples.append(memory())
    require(peak < 1, "unexpected output peak", case, peak)
    if case == "silence":
        require(np.abs(y[-1]).max() < 1e-6, "tail after long silence")
    else:
        require(.001 < peak, "unexpected output level", case, peak)
    row = metrics(stamps, fs, n, cpu, samples)
    row.update(telemetry.report())
    row.update(generation=gen, case=case, peak=peak, model_updates=read_i(page, 336)-updates)
    if resume_onset is not None:
        row["restart_onset_samples_lr"] = resume_onset
    if case == "silence":
        row["last_block_peak"] = float(np.abs(y[-1]).max())
    if case == "automation":
        row["acknowledged_parameter_changes"] = loops
    if case in ("steady", "resume"):
        require(row["model_updates"] > 0, "no inference", case)
    report_row(row)
    return row


def run_vst(args):
    matrix = [(32000, 80, 4400), (44100, 128, 4400), (44100, 441, 4400),
              (48000, 64, 12500), (48000, 128, 8500), (48000, 480, 22500),
              (48000, 1024, 3100), (96000, 256, 6500), (96000, 960, 3500),
              (192000, 960, 3600), (192000, 192, 3600)]
    rows, checks = [], []
    for k, (fs, n, loops) in enumerate(matrix):
        gens = [args.generation] if args.generation else ([4, 3] if k % 2 else [3, 4])
        for gen in gens:
            host = Host(fs, block=n, lib=str(STAGED.relative_to("work").with_suffix("")))
            try:
                checks.append(verify(host, fs, n, gen))
                jobs = [("steady", loops)]
                if (fs, n) == (48000, 480):
                    jobs.extend([("gated", 5000), ("switch", 5000), ("automation", 5000),
                                 ("silence", 6000), ("resume", 3000), ("asymmetric", 5000)])
                if (fs, n) == (192000, 192):
                    jobs.append(("asymmetric", 3600))
                for case, count in jobs:
                    rows.append(exercise(host, fs, n, gen, case, min(count, 400) if args.quick else count))
            finally:
                host.close()
        if len(gens) == 2:
            require(checks[-1]["wet_fingerprint"] != checks[-2]["wet_fingerprint"],
                    "both models produced identical audio", fs, n)
    return rows, checks


if __name__ == "__main__":
    isolated("perf4", run_vst)
