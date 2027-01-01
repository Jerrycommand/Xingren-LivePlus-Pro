"""Offline proxies for aligned 48 kHz stereo, requiring only NumPy.

compare(dry, wet, live) takes three equal (samples, 2) arrays. Lower mel_*_db
means closer to the Live long-term spectrum after level matching. Both
128 ms windows and 32 ms circular subwindows contribute equal weight. Positive
mel_gain_db favors wet. Live is never subtracted sample by sample. K weighting
is an STFT approximation. Peak is a sample peak, not oversampled true peak.
No recording, file access, resampling, normalization of the actual DSP output,
or inference about listener preference. Run this module for synthetic tests.
"""
from functools import lru_cache
import time

import numpy as np

FS = 48000
LONG, HOP, SHORT = 6144, 4800, 1536  # 128 ms, 100 ms, 32 ms
BANDS = 64
FLOOR = -120.0


@lru_cache(None)
def _plan(n, hop, short):
    # Flat window with complementary sine/cosine ramps. Overlapping squared
    # windows sum to one except at the outer edges. 100 ms hop.
    overlap = n - hop
    w = np.ones(n, dtype=np.float32)
    w[:overlap] = np.sin((np.arange(overlap) + .5) * np.pi / (2*overlap))
    w[-overlap:] = w[:overlap][::-1]
    freq = np.fft.rfftfreq(n, 1/FS)
    z = np.exp((-2j*np.pi/FS) * freq)
    shelf = (1.53512485958697 - 2.69169618940638*z + 1.19839281085285*z*z) / (
        1. - 1.69065929318241*z + .73248077421585*z*z)
    hp = (1. - 2*z + z*z) / (1. - 1.99004745483398*z + .99007225036621*z*z)
    # One-sided Parseval weights convert FFT energy to channel-summed power.
    scale = np.full(len(freq), 2./(n*hop))
    scale[[0, -1]] *= .5
    k = (np.abs(shelf*hp)**2 * scale).astype("f")
    edges = 700 * np.expm1(np.linspace(np.log1p(25/700), np.log1p(18000/700), BANDS+2))
    up = (freq - edges[:-2, None]) / (edges[1:-1] - edges[:-2])[:, None]
    down = (edges[2:, None] - freq) / (edges[2:] - edges[1:-1])[:, None]
    mel = np.maximum(0., np.minimum(up, down)) * scale
    return w, k, mel, _kernel(n, short)


def _kernel(n, short):
    h = np.hanning(short)
    # For x and h of length n (h zero-padded), averaging |FFT(x * roll(h,s))|²
    # over all circular shifts s cancels the cross terms. After normalization
    # by mean(h²), this equals a circular convolution of |FFT(x)|² with
    # |FFT(h)|² / (n * sum(h²)). Time/track averaging commutes with convolution.
    kernel = np.abs(np.fft.fft(h, n))**2 / (n * (h @ h))
    return np.fft.rfft(kernel)


def _short_mean(one_sided, kernel):
    # Mirror before smoothing. One-sided Parseval weights must be applied later.
    full = np.concatenate((one_sided, one_sided[-2:0:-1]))
    return np.fft.irfft(np.fft.rfft(full) * kernel)[:len(one_sided)]


def _spectra(x, n=LONG, hop=HOP, short=SHORT):
    w, k, mel, kernel = _plan(n, hop, short)
    extra = (-len(x)) % hop
    left = (n - hop)//2
    padded = np.pad(x, ((left, left+extra), (0, 0)))
    frames = np.lib.stride_tricks.sliding_window_view(padded, n, axis=0)[::hop]
    a = np.multiply(frames, w, order="C")
    fft = np.fft.rfft(a, axis=-1)
    power = np.abs(fft)
    power *= power
    energy = power[:, 0] + power[:, 1]
    mean = energy.mean(0, dtype=np.float64) * ((len(x)+extra) / len(x))
    spectra = np.stack((mean, _short_mean(mean, kernel)))
    bands = np.einsum("ij,kj->ki", mel, spectra)
    # Four 100 ms hops per block. Clips below 400 ms use one block.
    p = np.einsum("ij,j->i", energy, k).astype(np.float64)
    if len(p) <= 4:
        return bands, np.array([p.sum() * hop / len(x)])
    if extra:
        p = p[:-1]
    blocks = np.lib.stride_tricks.sliding_window_view(p, 4).mean(1)
    return bands, blocks


def _lu(energy):
    return np.maximum(FLOOR, 10*np.log10(np.maximum(1e-15, energy)) - .691)


def _analyse(x):
    bands, power = _spectra(x)
    blocks = _lu(power)
    active = blocks >= -70.
    if active.any():
        active &= blocks >= _lu(power[active].mean()) - 10.
        loudness = float(_lu(power[active].mean()))
    else:
        loudness = FLOOR
    # Apply only a virtual gain to the two time-averaged power spectra.
    # The -90 dB floor at the common -23 LUFS reference bounds quiet bins.
    gain = 10**((-23. - loudness)/10.) if active.any() else 1.
    logmel = 10*np.log10(np.maximum(1e-9, bands*gain))
    return loudness, active, blocks, logmel


def _stereo(x):
    # Normalized zero-lag L/R inner product and side share of M/S energy.
    l, r = x.T
    ll = float(np.einsum("i,i->", l, l, dtype=np.float64))
    rr = float(np.einsum("i,i->", r, r, dtype=np.float64))
    lr = float(np.einsum("i,i->", l, r, dtype=np.float64))
    corr = np.clip(lr / max(1e-24, np.sqrt(ll*rr)), -1., 1.)
    side = np.clip(.5 - lr/(ll+rr), 0., 1.) if ll+rr > 1e-24 else 0.
    return corr, side


def _matrix(x):
    x = np.asarray(x)
    if x.ndim != 2 or x.shape[1] != 2 or not len(x) or x.dtype.kind != "f":
        raise ValueError("Expected a nonempty (samples, 2) floating-point ndarray")
    x = np.ascontiguousarray(x, dtype=np.float32)
    if not np.isfinite(x).all():
        raise ValueError("Nonfinite audio input")
    return x


def compare(dry, wet, live):
    """Return scalar proxies. Reject length mismatch rather than silently cropping.

    delta_lu is wet minus dry, without gain matching. Dynamic spans are P90-P10
    of 400 ms loudness on the same dry-active blocks. env_rmse_db removes the
    global loudness shift. side_* is a fraction of total stereo energy, 0 for
    identical channels and 1 for exact opposite polarity. Skip silent or
    below-gate comparisons when active == 0.
    """
    dry, wet, live = map(_matrix, (dry, wet, live))
    if not (dry.shape == wet.shape == live.shape):
        raise ValueError("Equal duration required")
    ld, keep, bd, md = _analyse(dry)
    lw, kw, bw, mw = _analyse(wet)
    ll, kl, _, ml = _analyse(live)
    err_dry = np.mean(np.abs(md-ml))
    err_wet = np.mean(np.abs(mw-ml))
    if keep.any():
        delta = np.percentile(np.stack((bd[keep], bw[keep])), (10, 90), axis=1)
        dyn_d, dyn_w = delta[1] - delta[0]
        envelope = np.sqrt(np.mean((bw[keep] - bd[keep] - (lw-ld))**2))
    else:
        dyn_d = dyn_w = envelope = 0.
    cd, sd = _stereo(dry)
    cw, sw = _stereo(wet)
    peak = max(-float(wet.min()), float(wet.max()))
    out = dict(
        active=float(keep.any() and kw.any() and kl.any()),
        lufs_dry=ld, lufs_wet=lw, lufs_live=ll, delta_lu=lw-ld,
        mel_dry_db=err_dry, mel_wet_db=err_wet, mel_gain_db=err_dry-err_wet,
        env_rmse_db=envelope, dyn_dry_db=dyn_d, dyn_wet_db=dyn_w, dyn_delta_db=dyn_w-dyn_d,
        peak=peak, peak_dbfs=max(FLOOR, 20*np.log10(max(1e-8, peak))),
        clip_frac=np.count_nonzero(np.abs(wet) >= 1.) / wet.size if peak >= 1. else 0.,
        corr_dry=cd, corr_wet=cw, side_dry=sd, side_wet=sw)
    if not np.isfinite(list(out.values())).all():
        raise ValueError("Nonfinite metric, check input scaling")
    return {k: float(v) for k, v in out.items()}


def _selftest():
    # Compare the optimized spectral estimate with every explicit window shift.
    n, q = 128, 32
    z = np.random.default_rng(413).normal(size=n)
    h = np.pad(np.hanning(q), (0, n-q))
    exact = np.mean([abs(np.fft.rfft(z*np.roll(h, j)))**2 for j in range(n)], axis=0)
    estimate = _short_mean(abs(np.fft.rfft(z))**2, _kernel(n, q))
    np.testing.assert_allclose(estimate, exact / np.mean(h*h), atol=1e-10)
    t = np.arange(FS*12) / FS
    s = (.1*np.sin(2*np.pi*1000*t)).astype("f")
    tone = np.column_stack((s, s))
    v = compare(tone[:FS], tone[:FS]*.5, -tone[:FS])
    assert abs(v["lufs_dry"]+20) < .12, v
    assert abs(v["delta_lu"]+6.0206) < .001
    assert v["env_rmse_db"] < .002 and abs(v["mel_gain_db"]) < .002
    assert v["side_dry"] < 1e-6 and v["corr_dry"] > .999
    silent = np.zeros((1000, 2), "f")
    assert compare(silent, silent, silent)["active"] == 0.
    inv = tone[:FS] * np.array([11., -11.], "f")
    v = compare(tone[:FS], inv, inv)
    assert v["peak"] > 1 and v["clip_frac"] > 0
    assert v["corr_wet"] < -.999 and v["side_wet"] > .999
    bad = silent.copy()
    bad[0, 0] = np.nan
    for x in (silent[:-1], bad, silent[:, 0], silent.astype("i")):
        try:
            compare(silent, x, silent)
        except ValueError:
            continue
        raise AssertionError("Invalid input accepted")
    rng = np.random.default_rng(419)
    dry = rng.standard_normal((len(t), 2), dtype=np.float32)
    dry *= (.049 + .036*np.cos(2*np.pi*.5*t[:, None])).astype("f")
    live = dry.copy()
    live[1:] += dry[:-1]*.76
    wet = .58*live
    v = compare(dry, wet, live)
    assert v["mel_dry_db"] > 1. and v["mel_wet_db"] < .001
    assert v["dyn_dry_db"] > 5. and v["mel_gain_db"] > 1.
    assert all(type(x) is float for x in v.values())
    print("PASS", {k: round(x, 5) for k, x in v.items()})
    trials = []
    for _ in range(7):
        start = time.perf_counter()
        compare(dry, wet, live)
        trials.append((time.perf_counter() - start)*1000.)
    print("12 s stereo, wall ms", np.round(trials, 2), "median", round(float(np.median(trials)), 2))


if __name__ == "__main__":
    _selftest()

