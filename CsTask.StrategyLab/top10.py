"""Опыт 13. Сравнение по границе десятого места с общими исходами."""
import numpy as np
import reconstruct as r
import tournament as t

def thresholds(panel,rng,mode,k):
    unique=r.roster(panel,mode,rng)
    ix,_=r.neighbors(r.features(unique),r.features(r.unique[None,:,:])[0],k)
    board=np.rint(r.repeated(unique)[:,:,0]*100).astype(int)
    return ix,np.sort(board)[:,-10],board.max(axis=1)-28

def explore():
    scales,values=t.load_cup()
    ids,panel,rng=t.panelgen(r.training,11690,60000)
    ix,cut,gap=thresholds(panel,rng,'mix',1200)
    scores=np.rint(panel[:,:r.width]*100).astype(int)
    totals=np.concatenate([values[g,0].sum(axis=1) for g in np.split(ids,60)])
    all_s=np.column_stack([scores,np.rint(totals/100).astype(int)])
    names=np.r_[r.names,np.array([f"L{x}" for x in scales])]
    for j in np.argsort((all_s<=cut[:,None]).sum(axis=0))[:25]:
        a=all_s[:,j]
        print(names[j],'all<=,<; selected <=,<; gap <=,<; q1,5,50',
              (a<=cut).sum(),(a<cut).sum(),(a[ix]<=cut[ix]).sum(),(a[ix]<cut[ix]).sum(),
              (a[ix]<=gap[ix]).sum(),(a[ix]<gap[ix]).sum(),np.quantile(a-cut,[.01,.05,.5]))
    print('spread',np.quantile((gap-cut+28)[ix],[.05,.5,.95]))

def rescue(data,scales,start,limit,change,ref=1,normal=1,divisor=100):
    m=len(data)
    scores=np.zeros(m)
    gap=np.zeros(m)
    use=np.zeros(m)
    a=np.where(scales==normal)[0][0]
    b=np.where(scales==change)[0][0]
    for i in range(100):
        on=(i>=start)&(gap<limit)
        x=data[np.arange(m),i,:,np.where(on,b,a)]
        scores+=x[:,0]
        gap+=x[:,2]+ref*(x[:,3]-x[:,2])
        use+=on
    return np.rint(scores/divisor).astype(int),use

def tune():
    scales,values=t.load_cup()
    ids,panel,rng=t.panelgen(r.training,11690,60000)
    ix,cut,gap=thresholds(panel,rng,'mix',1200)
    pick=np.union1d(ix,np.arange(6000))
    data=values[ids[pick]]
    base=np.rint(data[:,:,0,0].sum(axis=1)/100)
    ix=np.searchsorted(pick,ix)
    cut=cut[pick]
    gap=gap[pick]
    rows=[]
    for c in [1,1.03,1.06,1.12,1.25,.98,.90,.80]:
        for start in [0,50,80,90]:
            for limit in [-1200,-800,-400,0,400]:
                x,u=rescue(data,scales,start,limit,c)
                rows.append([int((x<=cut).sum()),int((x[ix]<=cut[ix]).sum()),int((x[ix]<=gap[ix]).sum()),float(np.mean(x-base)),c,start,limit,round(float(u.mean()),2)])
    for c in [1,1.03,1.06,1.12,1.25,.98,.90,.80]:
        print(sorted(v for v in rows if v[4]==c)[:3])

def dataset(part):
    if part=="fresh":
        blocks=np.loadtxt(r.file.parent/"fresh-peers.csv",delimiter=",")
        blocks[:,:r.width]/=10000
        scales,cup=t.load_cup(blocks,"fresh-cup.csv")
        seed=270581
    else:
        blocks=r.blocks
        scales,cup=t.load_cup()
        seed=383276
    with (r.file.parent/f"ten-{seed}.csv").open() as f:
        labels=f.readline().strip().split(",")
        scores=np.loadtxt(f,delimiter=",").reshape(len(blocks),2,len(labels))
    np.testing.assert_array_equal(scores[:,:,0],cup[:,:2,0])
    sl=slice(10000,None) if part=="check" else slice(0,10000)
    return blocks[sl],scales,cup[sl],labels,scores[sl]

def entrants(panel,observed,data,scales,rng,kind,precision=100):
    # До 40 заявок. Состав новых игроков не участвует в подборе серии.
    count=len(panel)
    pool=np.arange(2,r.width)
    freq=r.avg[r.width+pool]
    risk=r.board[:,1]
    sigma=np.maximum(9,risk*.105)
    weights=np.exp(-.5*((freq[None,:]-risk[:,None])/sigma[:,None])**2)
    if kind=='regular':
        p=(weights/weights.sum(axis=1,keepdims=True)).mean(axis=0)
    else:
        p=np.exp(-.5*((freq-130)/17)**2)
        p[np.char.startswith(r.names[pool],"ask")]*=2
    ix=rng.choice(pool,(count,40),p=p/p.sum())
    new=np.rint(panel[np.arange(count)[:,None],ix]*precision).astype(int)
    if kind=='graph':
        similar=np.stack([np.rint(data[:,:,0,np.where(scales==s)[0][0]].sum(axis=1)/(10000//precision))
                         for s in [.99,.995,1,1.005,1.01]],axis=1)
        subset=rng.integers(5,size=new.shape)
        mask=rng.random(new.shape)<.25
        new[mask]=similar[np.arange(count)[:,None],subset][mask]
    return np.column_stack((observed,new))

def future(part,selected=None):
    blocks,scales,cup,labels,scores=dataset(part)
    rows={}
    bars={}
    all_margin={}
    original={"train":[11690,61293],"check":[714561,291813],"fresh":[816321,69193]}
    for seed in original[part]:
        ids,panel,rng=t.panelgen(blocks,seed,120000)
        ratings=r.roster(panel,"mix",rng)
        ix,_=r.neighbors(r.features(ratings),r.features(r.unique[None,:,:])[0],2400)
        board=np.rint(r.repeated(ratings[ix])[:,:,0]*100).astype(int)
        leader=board.max(axis=1)
        for conditioned,pick in [(True,ix),(False,np.arange(2400))]:
            if not conditioned and part=="train": continue
            observed=board if conditioned else np.rint(r.repeated(ratings[pick])[:,:,0]*100).astype(int)
            sub=ids[pick]
            pts=np.concatenate([scores[g,0].sum(axis=1) for g in np.split(sub,12)])
            data=cup[sub]
            late=t.race(data,scales,1.15,700,0,1.25,80)[0]
            z=np.rint(pts/100).astype(int)
            cols=dict(zip(labels,z.T))
            cols["cup"]=np.rint(late/100)
            cols["rescue"]=rescue(data,scales,80,0,1.03)[0]
            for scale in [.99,.995,1.005,1.01,1.02,1.03,1.06,1.12]:
                cols[f"L{scale}"]=np.rint(data[:,:,0,np.where(scales==scale)[0][0]].sum(axis=1)/100)
            names=selected or list(cols)
            x=np.stack([cols[j] for j in names],axis=1)
            for family in ['regular','strong','graph']:
                joined=entrants(panel[pick],observed,data,scales,rng,family)
                cases=([0,5,10,20,40] if family=="regular" else [5,10,20,40]) if conditioned else [20]
                for n in cases:
                    cut=np.sort(joined[:,:18+n])[:,-10]
                    tag=family+str(n) if conditioned else 'random_'+family
                    if conditioned:
                        bars.setdefault(tag,[]).append(cut-leader+34544)
                    win=x>cut[:,None]
                    tie=x==cut[:,None]
                    vals=np.stack([win.sum(axis=0),tie.sum(axis=0),
                        (win&~win[:,0:1]).sum(axis=0),(~win&win[:,0:1]).sum(axis=0)],axis=1)
                    rows[tag]=rows.get(tag,0)+vals
                    # Для надёжности при точном переносе всех 18 строк со скриншота.
                    if n==0:
                        all_margin.setdefault('published',[]).append(x-leader[:,None]+28)
                if conditioned and family!="graph":
                    base=np.rint(r.board[:,0]*100).astype(int)
                    added=joined[:,18:]-leader[:,None]+34544
                    for n in [5,10,20,40]:
                        cut=np.sort(np.column_stack([np.tile(base,(len(added),1)),added[:,:n]]))[:,-10]
                        bars.setdefault("exact_"+family+str(n),[]).append(cut)
                        all_margin.setdefault("exact_"+family+str(n),[]).append(x-leader[:,None]+34544-cut[:,None])
            del data
    for tag,a in all_margin.items():
        margin=np.concatenate(a)
        win=margin>0
        rows[tag]=np.stack([win.sum(axis=0),(margin==0).sum(axis=0),
            (win&~win[:,0:1]).sum(axis=0),(~win&win[:,0:1]).sum(axis=0)],axis=1)
    if part=="train":
        print("train strict %, scenario columns",list(rows)[:13])
        merit=np.array([v[:,0] for k,v in rows.items() if k.startswith(("regular","strong")) and k!="regular0"]).mean(axis=0)
        for j in np.argsort(-merit):
            print(names[j],round(merit[j]/48,2),*[round(v[j,0]/48,1) for v in rows.values()][:13])
    else:
        print(part,names)
        for tag,v in rows.items():
            q=np.quantile(np.concatenate(bars[tag]),[.1,.5,.9]) if tag in bars else []
            print(tag,'quantiles',q,'strict',v[:,0],'ties',v[:,1],'gain/lost',v[1,2:])
    return rows,bars

def validate():
    selected=["linear","higher0.3","cup","vote0.5","count0.75","blend0.3","blend0.75","L1.03","rescue","base0.5"]
    a,b=future("check",selected)
    c,d=future("fresh",selected)
    print("Combined in order",selected)
    for k in a:
        sums=a[k]+c[k]
        print(k, *np.round(sums[:,0]/96,2),"shared",*np.round(sums[:3,:2].sum(axis=1)/96,2),
              "delta",round((a[k][1,0]-a[k][0,0])/48,2),round((c[k][1,0]-c[k][0,0])/48,2))
    for k in a:
        if k not in b: continue
        print("cut",k,np.quantile(np.concatenate(b[k]+d[k]),[.1,.5,.9])/100)
    for title in ["regular","strong","exact_regular","exact_strong","graph"]:
        z=np.stack([a[title+str(n)]+c[title+str(n)] for n in [5,10,20,40]])
        print("average",title,np.round(z[:,:,0].mean(axis=0)/96,3))

if __name__=="__main__":
    import sys
    actions={"explore":explore,"tune":tune,"train":lambda:future("train"),"validate":validate}
    actions[sys.argv[1] if len(sys.argv)>1 else "validate"]()

