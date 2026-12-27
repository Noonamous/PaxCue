"""Exercise isolated Windows worker protocols without selecting physical devices.
Pass extracted Release folder and optionally the prior local native Release folder.
"""
from pathlib import Path
import subprocess as sp
import struct, os, sys, tempfile, time

release = Path(sys.argv[1]).resolve()
worker = release / "PaxCue.Worker.dll"
dot = str(Path(os.environ["ProgramW6432"]) / "dotnet/dotnet.exe")
assert worker.is_file() and sys.flags.optimize == 0

def check(native, tmp):
    def command(role):
        return [str(Path(sys.argv[2]).resolve() / (role+".exe"))] if native else [dot, str(worker), role]

    def run(role, *args, data=b"", success=True):
        process = sp.run(command(role) + list(map(str, args)), input=data, capture_output=True, timeout=30)
        assert (process.returncode == 0) == success, (role,process.returncode,process.stderr)
        return process.stdout

    results = {}
    for role, header, size in [
        ("LiveCamera", b"STCAM01\0"+struct.pack("<ii",160,90),160*90*4*3),
        ("ProcessAudio", b"STAUD01\0"+struct.pack("<iii",48000,2,16),3840*4),
    ]:
        with sp.Popen(command(role)+["--synthetic"],stdin=sp.PIPE,stdout=sp.PIPE,stderr=sp.PIPE) as child:
            try:
                assert child.stdout.read(len(header)) == header
                payload = child.stdout.read(size)
                assert len(payload) == size
                child.communicate(b"q",timeout=3)
                assert child.returncode == 0
            finally:
                if child.poll() is None:
                    child.kill()
            results[role] = payload
    assert results["LiveCamera"][:4] == bytes((10,100,220,255))
    assert results["LiveCamera"][160*90*4:][:4] == bytes((10,60,220,255))
    assert max(struct.unpack("<7680h",results["ProcessAudio"])) == 7000
    for bad in [("--presenter",),("--presenter",str(os.getpid()),"0"),("--presenter","0","0")]:
        assert not run("ProcessAudio",*bad,success=False)
    assert not run("LiveCamera","--camera","",success=False)
    assert not run("RenderAudio","--render","invalid-endpoint",success=False)
    results["sink"] = run("RenderAudio","--discard",data=b"\x00\x80\xff\x7f"*1001)
    assert results["sink"].splitlines() == [b"READY",b"DONE 1001 32768"]
    film=tmp/"clip.mp4"
    for data in (b"", b"\x02", bytes(320*180*3+1)):
        run("MediaEncoder",film,320,180,24,"--audio",data=data,success=False)
        if film.exists():
            film.unlink()
    pcm = struct.pack("<hhhh", 2300,-1700,-500,600)*1000
    data=(bytes(320*90*3)+b"\xff"*(320*90*3)+pcm)*24
    run("MediaEncoder",film,320,180,24,"--audio",data=data)
    results["video"]=run("MediaEncoder","--probe",film).split()
    results["audio"]=run("MediaEncoder","--probe-audio",film).split()
    assert results["video"][:2] == [b"320",b"180"]
    assert int(results["video"][2])>200 and int(results["video"][3])<40
    rate,ch,samples,peak = map(int,results["audio"])
    assert (rate,ch)==(48000,2) and 48000<=samples<=53000 and peak>1000
    hd = tmp/"hd.mp4"
    frames=bytes([40,80,100])*(1280*720*24)
    before=time.perf_counter()
    run("MediaEncoder",hd,1280,720,24,data=frames)
    print("Native" if native else "Managed","24 HD frames incl. startup (ms)",round(1000*(time.perf_counter()-before)),results["video"],results["audio"])
    results["hd"]=run("MediaEncoder","--probe",hd).split()
    assert results["hd"][:2]==[b"1280",b"720"]
    return results

with tempfile.TemporaryDirectory() as folder:
    managed=check(False,Path(folder))
with tempfile.TemporaryDirectory() as folder:
    if len(sys.argv)>2:
        old=check(True,Path(folder))
        for key,value in old.items():
            if key=="ProcessAudio":
                # Synthetic sine generation rounds at the edge of a PCM unit.
                expected=struct.unpack("<7680h",value)
                actual=struct.unpack("<7680h",managed[key])
                assert max(abs(x-y) for x,y in zip(expected,actual))<=1
            else:
                assert managed[key]==value,key
print("Worker protocol checks passed.")

