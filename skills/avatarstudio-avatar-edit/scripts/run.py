"""Project-local AvatarStudio runner. Python 3.12+, Windows, standard library."""
import argparse, ctypes, hashlib, json, os, re, shutil, subprocess, sys, time, traceback
from pathlib import Path

ROOT=Path(__file__).resolve().parent.parent
M=1024**2
CAP=dict(inputs=64,text=16*M,objects=4096,refs=20000,fields=100000,
         work=64*M,output=16*M,edges=1000000)

def need(ok,reason):
    if not ok:
        raise RuntimeError(reason)

class Budget:
    def __init__(self):
        self.end=time.monotonic()+60
        self.used=dict.fromkeys(CAP,0)
    def tick(self):
        need(time.monotonic()<=self.end,"TIMEOUT")
    def add(self,key,n=1):
        self.tick()
        self.used[key]+=n
        need(self.used[key]<=CAP[key],"LIMIT_"+key)

def absolute(value):
    p=Path(value)
    need(p.is_absolute() and p.drive.endswith(":") and ".." not in p.parts,"local absolute path required")
    for item in [*reversed(p.parents),p]:
        need(not item.is_symlink() and not item.is_junction(),"linked path")
    return p

def asset(value):
    parts=value.split("/")
    need(parts[0]=="Assets" and len(parts)>1 and all(
        x and x not in (".","..") and not x.endswith((" ",".")) and not Path(x).is_reserved()
        and not any(c in x for c in '\\:*?"<>|') for x in parts),"invalid asset path")
    return absolute(PROJECT/value)

def sha(p):
    need(p.is_file() and p.stat().st_size<=8*M,"missing or oversized "+str(p))
    b.add("work",p.stat().st_size)
    return hashlib.sha256(p.read_bytes()).hexdigest()

def snapshot(label,items):
    files=sorted(set(items))
    need(len(files)<=CAP["inputs"],"LIMIT_inputs")
    data={x:sha(asset(x)) for x in files}
    save(label,data)
    return data

def save(name,d):
    with (out/(name+".json")).open("x",encoding="utf8") as f:
        json.dump(d,f,ensure_ascii=False,indent=2)

def read(stage,key):
    return json.loads((out/stage/(key+".json")).read_text(encoding="utf-8-sig"))

class Mem(ctypes.Structure):
    _fields_=[("size",ctypes.c_ulong),("faults",ctypes.c_ulong),("peak",ctypes.c_size_t),
              ("current",ctypes.c_size_t),("rest",ctypes.c_size_t*6)]

def launch(out,b,method):
    k=ctypes.WinDLL("kernel32")
    env=dict(os.environ,AVEDIT_REPORT=str(out),AVEDIT_PREVIEW=str(out.parent/"Preview"),
             AVEDIT_ASSETS=str(PROJECT/"Assets"),AVEDIT_VERSION=version,
             AVEDIT_BASE=args.base,AVEDIT_PART=args.part,AVEDIT_OUTPUT=args.output)
    tmp=out/"temp"
    tmp.mkdir()
    env.update(TEMP=str(tmp),TMP=str(tmp))
    command=[str(EXE),"-batchmode","-nographics","-quit","-projectPath",str(PROJECT),
          "-logFile",str(out/"unity.log"),"-executeMethod","AvatarStudioEdit.Fit."+method]
    start=time.monotonic()
    b.tick()
    p=subprocess.Popen(command,cwd=PROJECT,env=env,creationflags=subprocess.CREATE_NO_WINDOW)
    h=ctypes.c_void_p(int(p._handle))
    metrics=dict(pid=p.pid,method=method,samples=[],timeout=False)
    try:
        while p.poll() is None:
            m=Mem()
            m.size=ctypes.sizeof(m)
            v=ctypes.c_ulong()
            if k.GetProcessHandleCount(h,ctypes.byref(v)) and k.K32GetProcessMemoryInfo(h,ctypes.byref(m),m.size):
                metrics["samples"].append([round(time.monotonic()-start,3),v.value,m.current,m.peak])
            if time.monotonic()>b.end:
                metrics["timeout"]=True
                break
            time.sleep(.1)
    finally:
        if p.poll() is None:
            p.kill()
        p.wait()
        metrics.update(exit=p.returncode,seconds=time.monotonic()-start)
        (out/"metrics.json").write_text(json.dumps(metrics,indent=1))
        print(p.pid,p.returncode,metrics["seconds"],"timeout",metrics["timeout"])
        if not tmp.is_symlink() and not tmp.is_junction() and tmp.resolve().parent==out:
            shutil.rmtree(tmp)
    b.tick()
    need(p.returncode==0 and metrics["samples"] and not metrics["timeout"],"Editor failed or unmeasured")


def step(method):
    dest=out/method
    dest.mkdir()
    launch(dest,b,method)
    log=dest/"unity.log"
    b.add("text",log.stat().st_size)
    msg=log.read_text(errors="replace")
    flags=re.findall(r"^FIT_OK "+method+r" (PASS|CONDITIONAL)\s*$",msg,re.M)
    need(len(flags)==1 and not re.search(r"error CS\d+|\w+Exception:|Aborting batchmode",msg),"check "+str(log))
    for p in dest.glob("*.json"):
        b.add("output",p.stat().st_size)
    return flags[0]=="CONDITIONAL"

def run():
    need(os.name=="nt" and sys.version_info>=(3,12),"Windows Python 3.12+ required")
    need(EXE.is_file() and EXE.name.lower()=="unity.exe" and version.startswith("2022.3."),"Editor/version")
    need(not (PROJECT/"Temp/UnityLockfile").exists(),"close project")
    paths=[args.base,args.part,args.output]
    need(len({x.casefold() for x in paths})==3 and all(x.lower().endswith(".prefab") for x in paths),"distinct prefabs")
    target=asset(args.output)
    need(target.parent.is_dir() and not target.exists() and not asset(args.output+".meta").exists(),"new output only")
    files=[x+y for x in paths[:2] for y in ("",".meta")]
    for key,n in dict(objects=512,fields=32768,refs=512,edges=32768,work=8*4096*512).items():
        b.add(key,n)
    initial=snapshot("initial",files)
    if args.mode=="check":
        return "PREFLIGHT_ONLY"
    for name in ("Analyze.cs","Fit.cs"):
        need(sha(asset("Assets/Editor/AvatarStudioEdit/"+name))==sha(ROOT/"unity"/name),"deploy matching Editor sources")
    c=step("Preview")
    for src in ("base","part"):
        for dep in read("Preview",src)["dependencies"]:
            need(dep.startswith("Assets/"),"non-project dependency "+dep)
            files.extend([dep,dep+".meta"])
    b.add("inputs",len(set(files))+2)
    pre=snapshot("before",files)
    need(initial.items()<=pre.items(),"inputs changed")
    if args.mode=="plan":
        return "CONDITIONAL" if c else "PASS"
    c=step("Assemble") or c
    files.extend([args.output,args.output+".meta"])
    post=snapshot("after-assembly",files)
    need(pre.items()<=post.items(),"source change")
    c=step("Reload") or c
    need(snapshot("after-reload",files)==post,"asset change")
    for src in ("base","part"):
        need(read("Preview",src)==read("Assemble",src)==read("Reload",src),"source drift")
    orig=read("Preview","compatibility")
    verified=read("Reload","verified-map")
    need(orig["sourceArrayHash"]==verified["sourceArrayHash"] and
         len(orig["remap"])==len(verified["remap"])>0,"slot mismatch")
    for i,(old,row) in enumerate(zip(orig["remap"],verified["remap"])):
        need(row["originalIndex"]==row["newIndex"]==i and
             old["baseArrayIndex"]==row["baseArrayIndex"] and old["source"]==row["source"],"remap drift")
    b.tick()
    return "CONDITIONAL" if c else "PASS"

if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    for name in ("project","unity","base","part","output","report"):
        parser.add_argument("--"+name,required=True)
    parser.add_argument("--mode",choices=["check","plan","assemble"],default="check")
    args=parser.parse_args()
    PROJECT=absolute(args.project)
    EXE=absolute(args.unity)
    out=absolute(args.report)
    need(not out.is_relative_to(PROJECT) and not out.is_relative_to(ROOT),"report outside project and skill")
    out.mkdir()
    b=Budget()
    status="BLOCKED"
    try:
        version=re.search(r"^m_EditorVersion: (\S+)",absolute(PROJECT/"ProjectSettings/ProjectVersion.txt").read_text(),re.M)[1]
        status=run()
    except Exception:
        (out/"error.txt").write_text(traceback.format_exc(),encoding="utf8")
        raise
    finally:
        save("result",dict(status=status,mode=args.mode,request=vars(args),seconds=time.monotonic()-b.end+60,
            budget=b.used,verified=args.mode=="assemble" and status in ("PASS","CONDITIONAL")))
        print(status)
