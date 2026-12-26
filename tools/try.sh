#!/bin/bash
# Draws once and compares, then runs the installed Snowdrift on this X11 screen beside a window: a picture, the log, and how much processor it uses.
mkdir -p test; set -o pipefail
snowdrift --selftest test/selftest.png | tee test/selftest.txt || exit 1
openbox & sleep 1
xsetroot -solid "#24477A"; picom --backend xrender --no-vsync > test/picom.txt 2>&1 & sleep 2
xterm -geometry 120x30+400+300 -T "A window" & sleep 2
snowdrift --tray > test/run.txt 2>&1 & p=$!
sleep 12
t() { awk '{print $14+$15}' /proc/$p/stat; }
a=$(t) || { echo "It stopped"; cat test/run.txt; exit 1; }; sleep 10; b=$(t)
echo "Processor: $(( (b-a) * 100 / $(getconf CLK_TCK) / 10 ))% of one core (the graphics are done by the processor here too). Memory: $(grep VmRSS /proc/$p/status)" | tee test/cpu.txt
import -window root test/screen.png
xwininfo -root -tree | grep -i snowdrift
snowdrift; sleep 6; import -window root test/settings.png # a second start opens the settings
kill $p; sleep 2; kill -0 $p 2>/dev/null && { echo "It didn't quit"; exit 1; }
cat test/run.txt; find ~ -path '*nowdrift/log.txt' -not -path '*/work/*' -exec cp {} test/log.txt \;
cat test/log.txt; ! grep -E "Snow stopped|Can't start|No graphics" test/log.txt
