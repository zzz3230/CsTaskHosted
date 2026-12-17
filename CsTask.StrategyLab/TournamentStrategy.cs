namespace CsTask.StrategyLab;

/// <summary>Лабораторный вариант для 10 000 последовательных семестров, дни 1..100.</summary>
public sealed class TournamentStrategy : ISkipStrategy
{
    readonly GraphStrategy graph = new();
    readonly double[] odds=new double[6], losses=new double[6];
    int lastDay, completed, mine, shadow, mySkips, shadowSkips;
    double gap;
    bool locked;
    public string Name => "Cup-Late";
    internal double CurrentScale { get; private set; }=1.15;

    internal static int Skip(double scale,int prior,ReadOnlySpan<double> odds,ReadOnlySpan<double> losses)
    {
        int mask=0;
        for(int j=0;j<6;j++)
            if(odds[j]>scale*(100+prior+losses[j])) mask|=1<<j;
        return mask;
    }

    // Если студент вылетел, исходы дня скрыты. Распределяем риск между
    // пропущенными парами, чтобы оценить потери относительно виртуального соперника.
    internal static double Lost(int mine,int other,int prior,ReadOnlySpan<double> odds,ReadOnlySpan<double> losses)
    {
        double total=0,diff=0;
        for(int bits=mine;bits!=0;bits&=bits-1)
        {
            int j=int.TrailingZeroCount(bits);
            double p=1/(1+odds[j]);
            total+=p;
            if((other&(1<<j))==0) diff-=p*(100+prior+losses[j]);
        }
        return total==0 ? 0 : diff/total;
    }

    void Start()
    {
        if(lastDay!=0)
        {
            // До следующего семестра не читаем исходы дня, на котором вылетели.
            // На 100-й день обе политики пропускают одинаковые пары.
            if(lastDay==100)
                gap+=shadowSkips<0 ? 100+mySkips : mySkips-shadowSkips;
            else if(shadowSkips>=0)
                gap+=Lost(mine,shadow,shadowSkips,odds,losses);
            completed++;
        }
        if(completed==10000)
        {
            completed=0;
            gap=0;
            locked=false;
        }
        if(completed%100==0)
        {
            locked |= gap>=700;
            CurrentScale=locked ? 1 : completed>=8000 && gap<300 ? 1.25 : 1.15;
        }
        mySkips=shadowSkips=0;
    }

    public bool[] DecideDay(int day,IReadOnlyStudentHistory history)
    {
        int asked=0;
        if(day==1) Start();
        else
        {
            for(int j=0;j<6;j++)
                if(history.Attended(day-1,(Subject)j) && history.WasAsked(day-1,(Subject)j)==true)
                    asked|=1<<j;
            Commit(asked);
        }
        graph.CupDay(day,asked,odds,losses,out _);
        mine=Skip(CurrentScale,mySkips,odds,losses);
        shadow=shadowSkips<0 ? 0 : Skip(1,shadowSkips,odds,losses);
        lastDay=day;
        if(day==100) Commit(0);
        var result=new bool[6];
        for(int j=0;j<6;j++) result[j]=(mine&(1<<j))==0;
        return result;
    }

    void Commit(int asked)
    {
        mySkips+=int.PopCount(mine);
        if(shadowSkips>=0)
            shadowSkips=(shadow&asked)!=0 ? -1 : shadowSkips+int.PopCount(shadow);
    }
}
// Один расчёт вероятностей и графа на день для всех турнирных вариантов.
public sealed partial class GraphStrategy
{
    internal void CupDay(int day,int yesterday,Span<double> odds,Span<double> losses,
        out double baseCost)
    {
        if (day==1)
        {
            Array.Fill(live,All);
            prev=ever=earned=0;
        }
        else
        {
            Update(live,prev,yesterday);
            prev=yesterday;
            ever|=prev;
        }
        double random=Math.ScaleB(30,1-day);
        double total=0;
        for(int j=0;j<6;j++)
        {
            int m=live[j], w=Weight(m);
            double det=w/(w+random);
            total+=det;

            double o=m==0 || (m&Positive[prev])!=0 ? 0 : 1+2*w/random;
            odds[j]=o;
            if(o>0 && o<=880 && o>=75)
                losses[j]=Estimate(j,day,random)-(101-day);
            else losses[j]=0;
        }
        baseCost=100+(101-day)*total*.6;

    }
}


