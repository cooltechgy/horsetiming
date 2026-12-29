# HorseTracker | Windows x64

Extract the whole package. Keep HorseTracker.exe beside yolox_tiny.onnx. The .NET runtime is bundled. The Microsoft Visual C++ 2015–2022 x64 redistributable may be required by ONNX Runtime. For live feeds install the NDI 6 runtime or SDK. Recorded video works without NDI.

## First rehearsal

1. Choose Car and Open video with a local H.264 MP4 or select the camera from the list and press Connect NDI. The preview is 16:9. All vehicles includes buses and trucks.
2. Click a turquoise detection. The selected target turns gold. Start tracking runs in preview. The speed slider adjusts maximum camera speed. Confidence filters weak detections.
3. For camera motion select the camera's own NDI stream. A vMix output can carry video without forwarding PTZ commands. Enable PTZ only works when the selected live receiver reports NDI PTZ support. Recorded clips never drive hardware.
4. Test at low speed with clear travel and the hardware controller available. If the camera turns away, press Esc and reverse the affected axis. Auto zoom is optional and aims for a subject roughly one third of the image width.
5. STOP or Esc requests zero speed. Loss of focus, uncertain matching or stalled inference also disables motion. After a network outage commands may never reach the camera. Configure physical or firmware travel limits and use the camera controller as backup. Tracking can switch identities in a crowd. Confirm visually before going on air.

For racing, choose Horse. This tracks a selected detection by position, velocity and size. It does not identify individual saddle numbers or determine the leader. Video stays local. Use a separate fixed feed for finish timing.

## Development

Open HorseTiming.sln and select HorseTracker as startup project, or run Build-Tracker.cmd. First build downloads and checks the SHA-256 of the YOLOX-Tiny model. The --test option runs the model and tracking sanity checks without a camera.

Detector weights from Megvii YOLOX, Apache 2.0, https://github.com/Megvii-BaseDetection/YOLOX/releases/tag/0.1.1rc0
Inference via Microsoft ONNX Runtime. NDI runtime supplied separately.
