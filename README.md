# HorseTiming | GHR broadcast prototype

Windows x64 console + OpenCV preview. Reads two fixed NDI camera feeds and sends a transparent 1080p BGRA timer named GHR Race Timer. Local operation only.

## Build

Install Visual Studio 2022 Desktop development with C++, CMake, OpenCV 4 Windows x64 and the NDI 6 SDK and runtime. Adjust these example paths in Developer Command Prompt. Include the folders containing the OpenCV and NDI runtime DLLs on PATH.

```bat
set "NDI_SDK_DIR=C:\Program Files\NDI\NDI 6 SDK"
set "PATH=C:\opencv\build\x64\vc16\bin;%NDI_SDK_DIR%\Bin\x64;%PATH%"
cmake -S . -B build -G "Visual Studio 17 2022" -A x64 -DOpenCV_DIR=C:/opencv/build
cmake --build build --config Release
ctest --test-dir build -C Release
build\Release\HorseTiming.exe
```

## Rehearsal

1. Enable camera NDI outputs in vMix. For recorded tests route aligned recordings to separate NDI outputs. Keep both feeds running. Add GHR Race Timer as an NDI overlay input.
2. Enter five space-separated numbers when prompted. Example `0 1 3 80 45` selects gate source 0, finish source 1, race 3, subtracts 80 ms of extra finish latency and ignores automatic crossings for the first 45 seconds. Restart to change race or inputs. Use a shared flash or clock in both feeds to measure relative latency. Positive means finish arrives later.
3. Focus preview and use lowercase keys. Press G and drag over closed gate doors, then Enter. Press F and draw a narrow vertical strip at the finish covering muzzle height, then Enter. Use fixed cameras and stable lighting. Avoid spectators and banners.
4. A captures both reference images. Arm with empty finish and closed gate. Sliders control percent of changed pixels required, minimum 1%. Two consecutive processed samples confirm a change. The first sample sets the time. O toggles overlay visibility.
5. S manually starts an armed race. M logs an additional manual mark using operator clock time. First mark freezes the displayed time. E ends detection. R clears state and hides output. Q exits. Each arm creates a race folder in the working directory with CSV and preview JPEGs for confirmed events. Images show confirmation frames.
6. Compare against manually reviewed footage before broadcast. Test signal loss, false triggers and camera latency on site.

## Limits

This is motion detection against a static reference. A crossing means the strip changed. It cannot distinguish horses from people, detect noses or identify saddle numbers. Overlapping horses can merge, gaps can produce duplicate marks, and camera movement can trigger false starts. A switched program feed is unsuitable. Receive timestamps include network jitter and the preview may skip frames. Milliseconds indicate display resolution only. Use provisional times only. No official photo finish, SQL sync or direct MP4 decoder.

On Linux CMake builds only the timing logic tests.
