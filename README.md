# HorseTiming • Windows x64

**Wireless gate** • See [setup, sensor wiring and bench tests](Gate/README.md) for the optional USB start receiver.

**Camera tracking** • Open [HorseTracker](Tracker/README.md) for live NDI and recorded car or horse tracking. Run Build-Tracker.cmd to publish it separately.

Open HorseTiming.sln with Visual Studio 2022 17.8+ and .NET desktop development for .NET 8, then press F5. Or double-click Build.cmd with the .NET 8 x64 SDK installed. It publishes and tests publish/HorseTiming.exe. No CMake or OpenCV installation is needed.

[Windows builds](https://github.com/cooltechgy/horsetiming/actions/workflows/windows.yml) publish a self-contained HorseTiming-Windows-x64 artifact after a successful run. Extract before running. The NDI library is external. Use the installed NDI 6 SDK or NDI 6 runtime on the machine with vMix. The app checks NDI_RUNTIME_DIR_V6 and standard SDK folders for Processing.NDI.Lib.x64.dll. Restart after installing. Without NDI, leave both feeds blank for manual timing.

## Rehearsal

1. Enable two independent fixed camera feeds in vMix. Refresh NDI, choose gate and finish, wait for both LIVE indicators. Use synchronized recordings via NDI to rehearse.
2. Drag over closed doors on the left and a narrow vertical strip at muzzle height on the right. Sliders set the percentage of changed pixels needed. Arm only with an empty finish and stationary cameras.
3. Set race number, extra finish latency in milliseconds (positive is subtracted from automatic results) and minimum race seconds. Measure the camera offset with a shared visible event. Arm captures the reference images.
4. Send timer enables the provisional graphic on GHR Race Timer. Add that NDI source in vMix. Manual start overrides the gate. Mark finish records an immediate manual mark regardless of minimum time. The first mark freezes the display while subsequent marks are logged. End stops detection. Reset clears the screen and keeps files.
5. Results opens Documents/HorseTiming. Each session has a CSV and camera confirmation JPEGs when available. Loss of signal stops automatic timing.

Motion triggers require two processed samples. Camera motion, occlusion, people and shadows can create missed or duplicate marks. This does not identify horses or noses. Timing uses local arrival times with processing and network jitter. Review against footage before broadcast. Unsuitable for official placing.

The original C++ files remain at repository root for backup. See [legacy instructions](legacy/Cpp.md).
