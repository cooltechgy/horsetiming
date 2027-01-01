# HorseTiming | automatic gate start

This is a broadcast prototype. Gate motion starts the timer once per armed race. It cannot release the gate. No phone, Wi-Fi or internet is needed on race day.

## Parts for a 1 km field trial

* Two Heltec WiFi LoRa 32 V3 boards with ESP32-S3, SX1262 and matching antennas. These images are specific to V3. Verify the radio band with your supplier before buying.
* One isolated three-wire magnetic contact such as SECO-LARM SM-226L-3Q, matching magnet and short two-core cable.
* Gate board power from a suitable USB power bank or compatible Heltec battery. Use a nonmetallic weather-resistant enclosure, secured cable and strain relief. The PC powers the receiver over a USB data cable.
* Confirm the permitted frequency, power, equipment approval and duty cycle in Guyana. No channel is preset. LoRa SF7, 125 kHz bandwidth, coding 4/5, private sync word, one heartbeat every two seconds and three opening packets. Group numbers separate kits but do not authenticate senders. Never use this for safety control or official adjudication.

## Program both boards

1. Attach each matching antenna before powering up. Connect only one board by USB. Close the timer and other serial applications.
2. Install Python 3 with the Windows py launcher. The flash script downloads esptool on first use. In PowerShell in the extracted folder run .\Setup.ps1 and choose the correct COM port. Choose gate for the board at the starting gate. Type FLASH only after checking the port. This overwrites the existing firmware and settings. The supplied merged binaries are for address 0x0.
3. Enter the approved center frequency in kHz, your numeric group and permitted conducted power in dBm (firmware accepts 1 through 14). Both boards need the same frequency and group. Blank leaves current settings unchanged. New images stay offline until configured. Re-run without typing FLASH to change settings later.
4. Repeat with receiver on the second board. Leave this board connected to the PC. If the port is missing check the USB data cable and Silicon Labs CP210x driver.

## Sensor

With the sensor disconnected from power, use a continuity meter to identify the pair that is open with the magnet nearby and closed when the magnet moves away. Connect those two isolated leads to gate GPIO4 and GND. Insulate the unused lead. Never feed gate power into the board or wire it to the release controller. Have the gate technician mount the sensor on the stationary frame and the magnet on the moving part, clear of animals and moving hardware. Set the gap so the contact changes at the desired start instant. A disconnected sensor looks like a closed gate. Verify both states before every race.

## Bench test first

1. Open HorseTiming.exe. Choose the receiver COM port under Wireless gate and click Connect USB. Wait for CLOSED, signal strength and approximate battery voltage. The voltage estimate is for an attached battery and needs checking against a meter. Ignore it when USB powered.
2. Move the magnet away. Check OPEN. Return the magnet and wait for CLOSED. Repeat several times. A gate already open cannot arm.
3. Leave both video inputs blank for the first test. Enter race number, press Arm and move the magnet away. The clock should start. Close and open again and confirm there is no restart. Press Mark finish, End, Results and check events.csv. Reset before the next test.
4. Arm with the gate closed and switch off the transmitter. After five seconds the clock should disarm. Restore power, reset and repeat. For manual fallback disconnect USB in the app after resetting.
5. Repeat at the farthest gate, with spectators and equipment in place. Test at least 30 releases. Record missed starts, false starts, and variation against independent synchronized reference footage. A 1 km link is a target to verify on site.
6. Start lag defaults to zero. The app subtracts elapsed time from sensor edge to packet transmission, including retries. It does not synchronize clocks. Enter separately measured residual radio and USB latency in Start lag, in milliseconds. Finish delay is the measured finish video latency. Verify both with a reference before broadcasting.
7. For live use, connect USB and choose only the finish NDI feed. Drag the finish strip, set minimum race seconds and arm with the finish clear. Enable Send timer and add GHR Race Timer to vMix. Video motion triggers are provisional. Review against footage.

## Developer build

Use PlatformIO Core in Gate and run pio run. For a directly attached board use pio run -e gate -t upload or pio run -e receiver -t upload. Configure with Setup.ps1 without FLASH. The desktop solution is HorseTiming.sln. Build.cmd publishes HorseTiming. Its --test option exercises the packet state machine and timing logic without a live radio.
