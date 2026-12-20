# RunMainThread profile — 2026-12-20

Device: POCO F3 (M2012K11AG), Android 13, 8 cores. Build: Dev (`DEBUG` enabled).
What was measured: `TaskTool.RunMainThread` (`Launcher/Tool/TaskTool.cs`).
Instrumentation (temporary, removed after the measurement): a DEBUG-only profiler in
`TaskTool.RunMainThread`; printed `[RMT]` lines to
logcat via `Console.WriteLine`. A `slow-spin` line was printed for any off-main call whose spin
lasted >= 50 ms; a `summary` line was printed whenever the first call after a 2 s window completed.

`RunMainThread` on a background thread posts to the main looper and then executes
`while (!doneMainThread) { }`, so its CPU cost equals the main-thread wait time at 100 % of one core.

## Real usage — Play Game (GameCloner.Setup + launch)

`adb -s 2cd8cc45 logcat | grep '[RMT]'` while broadcasting `MCP_PlayGame`:

```text
09:32:24.292 [RMT] summary win=2403ms calls=6(offMain=6) spinWall=62ms(~0.03core)
  iters=69861901 maxSpin=23ms@NewLine peakSpinners=1 exec=21ms maxExec=18ms@ShowBusyDialog
  procCpu=1672ms(0.70core) top=[NewLine:5c/40ms, ShowBusyDialog:1c/22ms]
09:32:27.213 [RMT] summary win=2934ms calls=5(offMain=5) spinWall=54ms(~0.02core)
  iters=71566560 maxSpin=23ms@NewLine peakSpinners=1 exec=4ms maxExec=1ms@NewLine
  procCpu=3102ms(1.06core) top=[NewLine:5c/54ms]
09:32:27.315 [RMT] slow-spin caller=CloseBusyDialog spin=58.4ms wait=24.1ms exec=34.3ms
  iters=79057462 iterRate=1354273/ms activeSpinners=0
```

- Main thread stayed responsive: every wait was 20–35 ms; total spin over the launch was 116 ms.
- The `procCpu` 0.7–1.06 core figures are mostly game cloning/AOT work, not the spin
  (`spinWall` 54–62 ms per ~2.5 s window is ~0.02–0.03 core).
- `CloseBusyDialog` spent 34 ms on the main thread dismissing the dialog; its caller thread spun
  for 58 ms — the spin includes the main thread's own `func()` execution time.
- Peak concurrent spinners = 1.

## Stress — main thread blocked 1.5 s / 3.0 s while a background thread calls RunMainThread

Temporary test hook (`Thread.Sleep(ms)` on main thread, background thread calls
`TaskTool.RunMainThread` after 100 ms). Same device/build:

```text
09:35:03.704 [RMT] slow-spin caller=ProfileSpin spin=1400.3ms wait=1400.2ms exec=0.1ms
  iters=1897534529 iterRate=1355089/ms activeSpinners=0
09:35:50.325 [RMT] slow-spin caller=ProfileSpin spin=2901.1ms wait=2901.1ms exec=0.0ms
  iters=3960475282 iterRate=1365148/ms activeSpinners=0
09:35:50.336 [RMT] summary win=48023ms calls=2(offMain=2) spinWall=4301ms(~0.09core)
  iters=5858009811 maxSpin=2901ms@ProfileSpin peakSpinners=1 exec=0ms
  procCpu=4385ms(0.09core) top=[ProfileSpin:2c/4301ms]
```

`adb shell top -b -n 4 -d 1 -H -p <pid>` during the 3 s test:

```text
  TID USER         PR  NI ... S[%CPU] ... TIME+ THREAD    PROCESS
31362 u0_a223      10 -10 ... R 99.0  ... 0:00.45 Thread-11 abc.smapi.gameloader
31362 u0_a223      10 -10 ... R  100  ... 0:01.44 Thread-11 abc.smapi.gameloader
```

- Spin duration ≈ main-thread block duration (2.9 s of 3.0 s); the spinner thread sat at 99–100 %
  CPU of one core the whole time.
- ~3.96 billion loop iterations in 2.9 s (~1.36 M iterations/ms) — a tight empty busy loop, not
  sleeping/parking.
- In the 48 s idle window the process's CPU time (4385 ms) matched `spinWall` (4301 ms) almost
  exactly: the spin was essentially all of the process's CPU while the app was otherwise idle.
- `procCpu` is `Process.GetCurrentProcess().TotalProcessorTime` delta; `spinWall` uses
  `Stopwatch` wall time per call, summed across calls.

## Conclusion

- Normal usage (main thread responds in ~20–35 ms): cost is small (~0.02–0.03 of one core over the
  task window, peak spin ~23–58 ms, single spinner). Measured normal paths are `TaskTool.NewLine`
  / `ShowBusyDialog` / `CloseBusyDialog` during Play Game / `GameCloner.Setup`.
- Cost scales exactly with main-thread stall time: every 1 s the main thread is blocked (GC, heavy
  I/O, page refresh, game/OS contention) adds 1 s of 100 % CPU on one background thread. On a
  low-end / older phone that already has little headroom this can add scheduler contention/heat and
  is the same busy-wait that amplifies an ANR situation.
- Fix applied 2026-12-20: `TaskTool.RunMainThread` now calls
  `MainThread.InvokeOnMainThreadAsync(func).GetAwaiter().GetResult()` off the main thread,
  which parks the calling thread instead of spinning (verified by the Play Game flow on the
  POCO F3); listed as item 1 in `Launcher/docs/performance.md`.
