"""Реконструкция места по обезличенным результатам, Python + NumPy."""
import sys
from pathlib import Path
import numpy as np

board = np.array([
    (345.44,120),(345.40,120),(345.30,133),(345.28,87),(345.25,124),
    (345.25,135),(345.22,112),(345.22,112),(345.22,112),(345.16,85),
    (345.03,153),(344.96,98),(344.80,167),(344.60,189),(343.78,254),
    (343.32,40),(342.31,260),(330.70,929)])
unique = np.delete(board,[7,8],axis=0)
file = Path(__file__).parent / "bin/Release/net10.0/replicas.csv"
with file.open() as stream:
    names=stream.readline().strip().split(",")
    blocks=np.loadtxt(stream,delimiter=",")
width=len(names)//2
names=np.array(names[:width])
if len(blocks)!=20000 or blocks.shape[1]!=2*width:
    raise ValueError("Для реконструкции нужен запуск 2000000 383276 replicas")
blocks[:,:width]/=10000
if "--reverse" in sys.argv:
    blocks=np.roll(blocks,10000,axis=0)
training=blocks[:10000]
holdout=blocks[10000:].reshape(100,100,-1).sum(axis=1)
avg=training.mean(axis=0)*100
if "--list" in sys.argv:
    for j in np.argsort(avg[width:]):
        print(names[j],round(avg[j],3),round(avg[width+j],1),round(avg[0]-avg[j],3))
    sys.exit()

# Формируем 16 разных вариантов, потом дублируем строку около 112 вылетов.
# Подбор по ожидаемому числу вылетов, без сведений об отдельных участниках.
def roster(panel, mode, rng, round_scores=True):
    slots=unique[:,1]
    pool=np.arange(2,width)
    if mode=="fixed":
        weights=np.where(np.char.startswith(names[pool],"fixed"),8.,1.)
    elif mode=="strong":
        weights=np.where(np.char.startswith(names[pool],"ask"),8.,1.)
    elif mode=="simple":
        weights=np.where(np.char.startswith(names[pool],"ask"),0.,1.)
    else:
        weights=np.ones(len(pool))
    # Приоритет центральным строкам, поочерёдный розыгрыш без возвращения.
    chosen=np.empty((len(panel),len(slots)),int)
    used=np.zeros((len(panel),len(pool)),bool)
    idx=np.arange(len(panel))
    for j in np.argsort(abs(slots-120)):
        sigma=max(9,slots[j]*.105)
        p=weights*np.exp(-.5*((avg[width+pool]-slots[j])/sigma)**2)
        cdf=np.cumsum(p*(~used),axis=1)
        k=(cdf<=rng.random(len(panel))[:,None]*cdf[:, -1:]).sum(axis=1)
        chosen[:,j]=pool[k]
        used[idx,k]=True
    scores=panel[idx[:,None],chosen]
    fails=panel[idx[:,None],width+chosen]
    if mode=="elite":
        # Один из участников уже использует сильную условную ставку.
        elite=np.flatnonzero(names=="ask1")[0]
        replace=np.flatnonzero(~(chosen==elite).any(axis=1))
        scores[replace,5]=panel[replace,elite]
        fails[replace,5]=panel[replace,width+elite]
    if mode=="loss":
        # Стресс-тест: непохожие эвристики дополнительно теряют немного безопасных прогулов.
        scores-=rng.uniform(0,.35,scores.shape)
    return np.stack((np.round(scores,2) if round_scores else scores,fails),axis=2)

def features(table):
    # Восемь первых разных строк охватывают места 1–10 на скриншоте.
    order=np.argsort(-table[:,:,0],axis=1)
    top=table[np.arange(len(table))[:,None],order[:,:8]]
    score=top[:,:,0]
    f=top[:,:,1]
    lead=score[:,0]
    spread=lead[:,None]-score
    return np.column_stack((lead/1.1,spread[:,[1,3,5,7]]/[.08,.12,.15,.18],
        f[:,0]/18, f[:,:3].mean(axis=1)/11, np.sort(f,axis=1)[:,[0,2,4,7]]/[12,12,12,18],
        f.mean(axis=1)/8))

def places(estimate,table):
    return 1+(np.round(estimate,2)[:,None]<table[:,0]).sum(axis=1)

def neighbors(train_x,x,k):
    dist=((train_x-x)**2).sum(axis=1)
    ix=np.argpartition(dist,k-1)[:k]
    return ix,np.sqrt(dist[ix].mean())

def repeated(t):
    return np.concatenate([t,np.repeat(t[:,6:7,:],2,axis=1)],axis=1)

def train_exp():
    rng=np.random.default_rng(11690)
    # Совместная повторная выборка блоков всех политик, 100 x 100 семестров.
    parts=[]
    for i in range(60):
        ids=rng.integers(len(training),size=(500,100))
        parts.append(training[ids].sum(axis=1))
    panel=np.concatenate(parts)
    obs=features(unique[None,:,:])[0]
    print('train/holdout',avg[0],holdout[:,0].mean(),'target',obs)
    validation=roster(holdout,"mix",rng)
    vx=features(validation)
    vb=repeated(validation)
    actual=holdout[:,0]
    real_rank=1+(np.round(actual,2)[:,None]<vb[:,:,0]).sum(axis=1)
    for mode in ["mix","simple","fixed","strong","loss","elite"]:
        ratings=roster(panel,mode,rng)
        tx=features(ratings)
        lead=ratings[:,:,0].max(axis=1)
        delta=panel[:,0]-lead
        # Проверяем чувствительность к абсолютному баллу лидера.
        window=np.flatnonzero(np.abs(lead-345.44)<.105)
        loc,_=neighbors(tx[window],obs,min(150,len(window)))
        selected=window[loc]
        adjusted=board[0,0]+delta[selected]
        print("strict",mode,len(window),np.round([lead[selected].mean(),np.median(adjusted),
            np.mean(places(adjusted,board)==1),np.mean(places(adjusted,board)<=3),
            np.median(panel[selected,1]),np.mean(panel[selected,0])],4))
        for k in ([150,600,1500] if mode=="mix" else [600]):
            ix,dist=neighbors(tx,obs,k)
            pred=delta[ix]+board[0,0]
            ranks=places(pred,board)
            quant=lambda y:np.round(np.quantile(y,[.05,.25,.5,.75,.95]),4)
            print(mode,k,'distance',round(dist,3),'score',quant(pred),'rank',quant(ranks),'first/top3/top5/top10',
                  np.round([(ranks<=i).mean() for i in [1,3,5,10]],3),
                  'tie',round((np.round(pred,2)==345.44).mean(),3),
                  'oracle',quant(panel[ix,1]-lead[ix]+board[0,0]),'fails',quant(panel[ix,width]))
            if k!=600: continue
            errors=[]; hits=[]; top=[]; rank_err=[]; distances=[]
            for j,row in enumerate(vx):
                near,d=neighbors(tx,row,k)
                distances.append(d)
                vals=delta[near]+validation[j,:,0].max()
                lo,med,hi=np.quantile(vals,[.05,.5,.95])
                errors.append(med-actual[j])
                hits.append(lo<=actual[j]<=hi)
                rank_err.append(abs(places(np.array([med]),vb[j])[0]-real_rank[j]))
                top.append((places(vals,vb[j])<=3).mean())
            print("  holdout mix MAE, bias, q90 abs, coverage, rankMAE, p3, true3, distance percentile",
                np.round([np.mean(np.abs(errors)),np.mean(errors),np.quantile(np.abs(errors),.90),
                 np.mean(hits),np.mean(rank_err),np.mean(top),np.mean(real_rank<=3),np.mean(np.array(distances)<=dist)],4))
            if mode=="mix":
                print("distribution of leader relative to observed",np.mean(lead<=345.44),
                    "strictly below 10th",np.mean(pred<345.155),
                    "avg rank",ranks.mean(),"median winner margin",np.median(delta[ix]))
                independent=np.random.default_rng(1076)
                # Сравниваем с одними из самых близких по средним политиками.
                rivals=np.argsort(np.abs(avg[2:width]-avg[0]))[:8]+2
                ind=panel[independent.integers(len(panel),size=(len(panel),8)),rivals]
                print("spread<=.28 independent vs shared",np.mean(np.ptp(ind,axis=1)<=.28),
                    np.mean(np.ptp(panel[:,rivals],axis=1)<=.28))
                # Переносимость на составы, отличные от обучающего.
                for other in ["simple","fixed","strong","elite","loss"]:
                    t=roster(holdout,other,np.random.default_rng(421))
                    e=[]
                    for j,q in enumerate(features(t)):
                        nn,_=neighbors(tx,q,k)
                        e.append(np.median(delta[nn])+t[j,:,0].max()-actual[j])
                    print("stress",other,"bias/MAE",np.round([np.mean(e),np.mean(np.abs(e))],4))
                print('matched mean leader, range, fails, f.lead',np.round([lead[ix].mean(),tx[ix,4].mean()*.18,tx[ix,-1].mean()*8,tx[ix,5].mean()*18],3))
                print('rank frequencies',np.bincount(ranks))
                print('winning outright',np.mean(np.round(pred,2)>345.44))
                print('average sorted scores and failures')
                sub=ratings[ix]
                print(sub[np.arange(k)[:,None],np.argsort(-sub[:,:,0],axis=1)].mean(axis=0).round(2))

if __name__=="__main__":
    train_exp()
