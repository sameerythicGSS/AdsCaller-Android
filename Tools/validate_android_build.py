from pathlib import Path
import os,subprocess,json,shutil,time,sys
from validate_matrix import prepare, UNITY, OUT, P

def main():
    combined=OUT/'android-first-Combined.unitypackage'
    deadline=time.time()+300
    while not combined.exists() and time.time()<deadline:time.sleep(1)
    if not combined.exists():raise RuntimeError('Combined export not ready')
    resume='--resume' in sys.argv
    upgrade='--upgrade' in sys.argv
    project=Path(json.loads((OUT/'build-results.json').read_text())[-1]['project']) if resume else OUT/'CleanProjects'/time.strftime('%Y%m%d-%H%M%S')/'build-smoke'
    if not resume:prepare(project)
    shutil.copy2(P/'Tools/AndroidBuildValidation.cs',project/'Assets/Editor/AndroidBuildValidation.cs')
    results=[]
    for step,method,extra,env in [
        ('empty',None,[],{}),
        ('import','PackageValidation.Import',[],{'ADS_IMPORT_PACKAGE':str(OUT/'AdsCaller-Android.unitypackage' if upgrade else combined)}),
        ('prepare','AndroidBuildValidation.Prepare',['-buildTarget','Android'],{}),
        ('apk','AndroidBuildValidation.Build',['-buildTarget','Android'],{'ADS_APK_OUTPUT':str(OUT/'Build/AdsCaller-Android-Validation.apk')})]:
        if resume and (step=='empty' or step=='import' and not upgrade):continue
        log=OUT/'Logs'/('build-'+step+'.log')
        args=[str(UNITY),'-batchmode','-nographics','-projectPath',str(project),'-logFile',str(log)]+extra
        if method!='PackageValidation.Import':args+=['-quit']
        if method:args+=['-executeMethod',method]
        proc=subprocess.run(args,env={**os.environ,**env},timeout=1200)
        results.append({'step':step,'exitCode':proc.returncode,'log':str(log),'project':str(project)})
        (OUT/'build-results.json').write_text(json.dumps(results,indent=2))
        print('build-'+step,proc.returncode,flush=True)
        if proc.returncode:raise SystemExit(proc.returncode)
if __name__=='__main__':main()
