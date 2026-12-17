"""Подбор и независимая проверка турнирных политик. См. results/12-tournament.md."""
import sys
import numpy as np
import reconstruct as r

def panelgen(data, seed, n=30000):
    rng=np.random.default_rng(seed)
    ids=rng.integers(len(data),size=(n,100))
    panel=np.concatenate([data[g].sum(axis=1) for g in np.split(ids,n//500)])
    # Сохраняем состояние генератора после этапа валидации в опыте 11.
    r.roster(np.zeros_like(r.holdout),"mix",rng)
    return ids,panel,rng

def select(panel,rng,mode="mix",k=600):
    table=r.roster(panel,mode,rng)
    features=r.features(table)
    indices,_=r.neighbors(features,r.features(r.unique[None,:,:])[0],k)
    return indices,np.rint(table[indices,:,0].max(axis=1)*100).astype(int)

def previous():
    ids,panel,rng=panelgen(r.training,11690)
    ix,lead=select(panel,rng)
    X=np.rint(panel[ix,:r.width]*100).astype(int)-lead[:,None]
    for j in np.argsort(-(X>0).mean(axis=0)):
        if j==1: continue  # Оракул недоступен участникам.
        print(r.names[j],(X[:,j]>0).sum(),(X[:,j]==0).sum(),(X[:,j]-X[:,0]).mean().round(2),np.mean(panel[ix,r.width+j]).round(1))

# Эксперимент 12. У каждого блока своя сумма наблюдаемых оценок отрыва.
def load_cup(blocks=r.blocks,filename="cup.csv"):
    with (r.file.parent/filename).open() as f:
        scales=np.fromstring(f.readline(),sep=",")
        values=np.loadtxt(f,delimiter=",").reshape(len(blocks),4,len(scales))
    np.testing.assert_array_equal(values[:,0,0],np.rint(blocks[:,0]*10000))
    np.testing.assert_array_equal(values[:,1,0],blocks[:,r.width])
    return scales,values

def outcomes(totals,lead):
    # Целочисленные сотые с округлением к ближайшему чётному при точном равенстве.
    return np.rint(totals/100).astype(int)-lead

def report(title,score,fails,base,lead):
    margin=outcomes(score,lead)
    old=outcomes(base,lead)
    rank=1+(34544+margin[:,None]<np.rint(100*r.board[:,0])).sum(axis=1)
    gain=(score-base)/10000
    print(title,"win tie top3 plus minus dmean p05 fails",np.round([
        np.mean(margin>0),np.mean(margin==0),np.mean(rank<=3),
        np.mean((margin>0)&(old<=0)),np.mean((margin<=0)&(old>0)),
        gain.mean(),np.quantile(gain,.05),fails.mean()],5))

def search():
    scales,values=load_cup()
    ids,panel,rng=panelgen(r.training,11690)
    ix,lead=select(panel,rng)
    data=values[ids[ix]]
    summed=data.sum(axis=1)
    base=summed[:,0,0]
    for j,c in enumerate(scales):
        report(f"fixed{c}",summed[:,0,j],summed[:,1,j],base,lead)
    best=[]
    for j,c in enumerate(scales):
        if j==0: continue
        extra=data[:,:,0,j]-data[:,:,0,0]
        for proxy in [2,3]:
            signal=data[:,:,proxy,j].cumsum(axis=1)
            for limit in [200,400,600,800,1000,1200,1500,2000]:
                hit=signal>=limit
                stop=np.where(hit.any(axis=1),hit.argmax(axis=1),99)
                s=base+extra.cumsum(axis=1)[np.arange(len(base)),stop]
                win=outcomes(s,lead)>0
                best.append((win.sum(),c,proxy,limit,round((s-base).mean()/10000,4)))
    for proxy in [2,3]:
        for side in [0,1]:
            print("lock",proxy,side,sorted([x for x in best if x[2]==proxy and (x[1]>1)==side],reverse=True)[:8])
    print("ramp")
    for mode in ["start","end","alternate"]:
        candidates=[]
        for j,c in enumerate(scales):
            extra=data[:,:,0,j]-data[:,:,0,0]
            for k in [10,25,50,75]:
                active={"start":np.arange(100)<k,"end":np.arange(100)>=100-k,
                        "alternate":np.arange(100)*k%100<k}[mode]
                s=base+extra[:,active].sum(axis=1)
                candidates.append(((outcomes(s,lead)>0).sum(),c,k))
        print(mode,sorted(candidates,reverse=True)[:6])

def race(data,scales,c,goal,ref=0,late=None,catch=None,trend=0,until=100):
    # Все решения определяются только предыдущими блоками.
    n=len(data)
    A=np.zeros(n)
    B=np.zeros(n)
    done=np.zeros(n,bool)
    points=np.zeros(n)
    fails=np.zeros(n)
    index=np.arange(n)
    j=np.where(scales==c)[0][0]
    h=np.where(scales==late)[0][0] if late else 0
    for b in range(100):
        gap=A+ref*(B-A)
        done|=(gap>=goal+trend*b/100)|(b>=until)
        alt=False if not late else (b>=catch)&(gap<goal-400)
        x=data[index,b,:,np.where(done,0,np.where(alt,h,j))]
        points+=x[:,0]
        fails+=x[:,1]
        A+=x[:,2]
        B+=x[:,3]
    return points,fails

def tune():
    scales,values=load_cup()
    ids,panel,rng=panelgen(r.training,11690)
    ix,lead=select(panel,rng)
    data=values[ids[ix]]
    base=data[:,:,0,0].sum(axis=1)
    best=[]
    for c in [1.03,1.06,1.08,1.12,1.15,1.20]:
        for goal in [400,700,1000,1300]:
            for ref in [0,.25,.5]:
                for late,catch in [(None,None),(1.2,60),(1.25,80),(.90,80),(.85,90)]:
                    s,f=race(data,scales,c,goal,ref,late,catch)
                    win=outcomes(s,lead)>0
                    best.append((int(win.sum()),c,goal,ref,late or 0,catch or 0,float(round((s-base).mean()/10000,4))))
    for group in [0,.90,.85,1.20,1.25]:
        print(group,sorted([x for x in best if x[4]==group],reverse=True)[:5])

def options(data,scales):
    idx=lambda scale:np.where(scales==scale)[0][0]
    def schedule(a):
        res=data[np.arange(len(data))[:,None],np.arange(100),:,a].sum(axis=1)
        return res[:,0],res[:,1]
    for c in [1,.90,.99,1.03,1.06,1.12]:
        yield str(c),schedule(idx(c))
    yield 'early',schedule(np.where(np.arange(100)<25,idx(1.02),0))
    yield 'alternate',schedule(np.where(np.arange(100)%2,idx(1.06),0))
    for title,args in [
        ("guard",(1.12,1000)),("fastlock",(1.08,700)),("aggr",(.90,200)),
        ("defend",(1.12,1000,.25,1.25,80)),("late",(1.15,700,0,1.25,80)),
        ("push",(1.12,700,0,.85,90)),("blend",(1.12,1000,.25))]:
        yield title,race(data,scales,*args)

def extra():
    scales,values=load_cup()
    ids,panel,rng=panelgen(r.training,68871,60000)
    for mode in ['mix','strong','fixed','elite']:
        ix,lead=select(panel,rng,mode,1200)
        data=values[ids[ix]]
        print(mode,[(k,round(float(np.mean(outcomes(a,lead)>0)),3)) for k,(a,f) in options(data,scales)])

def check(fresh=False,n=120000):
    if fresh:
        blocks=np.loadtxt(r.file.parent/"fresh-peers.csv",delimiter=",")
        blocks[:,:r.width]/=10000
        scales,values=load_cup(blocks,"fresh-cup.csv")
        ids,panel,rng=panelgen(blocks,816321,n)
    else:
        scales,values=load_cup()
        # Все блоки взяты из второй половины. Частоты соперников по-прежнему из первой.
        ids,panel,rng=panelgen(r.blocks[10000:],714561,n)
        ids+=10000
    for mode in ["mix","strong","elite","fixed","simple","loss"]:
        ix,lead=select(panel,rng,mode,n//50)
        data=values[ids[ix]]
        base=data[:,:,0,0].sum(axis=1)
        np.testing.assert_array_equal(base,np.rint(panel[ix,0]*10000))
        print(mode,len(ix))
        for title,(points,fails) in options(data,scales):
            if mode=="mix" or title in ["1","guard","late","fastlock"]:
                report(title,points,fails,base,lead)
            if mode=="mix" and title in ["1","late"]:
                margin=outcomes(points,lead)
                print("full",title,"wins,ties,top3,median,unrounded advantage",np.sum(margin>0),np.sum(margin==0),
                      np.sum(margin>=-14),np.median(points/10000-lead/100+345.44),
                      np.mean(points>100*lead))
        if mode=="mix":
            if not fresh:
                np.savetxt(r.file.parent/"cup-check.csv",ids[ix[:12]],fmt="%d",delimiter=",")
            # Дополнительное ограничение по абсолютному баллу.
            window=np.flatnonzero(np.abs(lead-34544)<=10)
            print("strict",len(window))
            for title,(pts,f) in options(data,scales):
                if title in ["1","late","guard"]: report(title,pts[window],f[window],base[window],lead[window])
        del data
    print("unfiltered")
    ix=np.arange(n//50)
    table=r.roster(panel[ix],"mix",rng)
    lead=np.rint(table[:,:,0].max(axis=1)*100).astype(int)
    data=values[ids[ix]]
    for title,(pts,f) in options(data,scales):
        if title in ["1","late","guard"]:
            print(title,"win tie mean fail",np.mean(outcomes(pts,lead)>0),np.mean(outcomes(pts,lead)==0),pts.mean()/10000,f.mean())
    print("100 original series")
    data=values[-10000:].reshape(100,100,4,len(scales))
    for title,(pts,f) in options(data,scales):
        if title in ["1","late","guard"]:
            print(title,np.round([pts.mean()/10000,pts.min()/10000,pts.max()/10000,f.mean()],5))

if __name__=="__main__":
    commands={"previous":previous,"search":search,"tune":tune,"extra":extra,
              "check":check,"fresh":lambda:check(True)}
    commands[sys.argv[1] if len(sys.argv)>1 else "check"]()
