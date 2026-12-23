cd /home/claude/chk/run && python3 build.py Test.cs Look.cs Sim.cs AirSim.cs && cd /tmp/fakeproj && timeout 110 dotnet /home/claude/chk/run/eds.dll /home/claude/chk/run "$@" 2>&1 | cut -c1-600
