namespace CsTask.StrategyLab;

public sealed partial class GraphStrategy
{
    internal void ReferenceCosts(int day, Span<double> estimates)
    {
        double random=Math.ScaleB(30,1-day);
        for(int i=0;i<6;i++) estimates[i]=SimpleStake(live,i,day,day-1,ever,random);
    }
}

// Режимы оценки одного и того же прогула по истории текущего семестра.
public sealed class TopTenStrategy : ISkipStrategy
{
    internal static readonly string[] Families=["base","count","ask","fixed","blend","vote","lower","higher"];
    internal static readonly double[] Levels=[.15,.30,.50,.75,1];
    internal static int Count => Families.Length*Levels.Length+1;
    internal static string Label(int index)=>index==0 ? "linear" :
        Families[(index-1)/Levels.Length]+Levels[(index-1)%Levels.Length];
    readonly GraphStrategy graph=new();
    readonly int variant;
    int prior;

    // Выбор для промежуточного рейтинга и будущих заявок, см. results/13-top10.md.
    public TopTenStrategy() : this(Array.IndexOf(Families,"higher")*Levels.Length
        +Array.IndexOf(Levels,.30)+1) {}
    internal TopTenStrategy(int index) => variant=index;
    public string Name => "TopTen-"+Label(variant);
    internal static int Decide(int index,int prior,ReadOnlySpan<double> odds,ReadOnlySpan<double> losses,
        double basic,ReadOnlySpan<double> ask)
    {
        if(index==0) return TournamentStrategy.Skip(1,prior,odds,losses);
        int family=(index-1)/Levels.Length;
        double level=Levels[(index-1)%Levels.Length];
        int skip=0;
        for(int j=0;j<6;j++)
        {
            double o=odds[j];
            if(o<75) continue;
            if(o>880) { skip|=1<<j; continue; }
            double linear=100+prior+losses[j];
            double baseCost=basic+prior;
            double count=100+prior+(basic-100)*5/6;
            double conditional=ask[j]+prior;
            double blend=(baseCost+count+conditional*1.1+310)*.25;
            double stake=family switch
            {
                0=>baseCost,
                1=>count,
                2=>conditional*1.05,
                3=>310,
                4=>blend,
                5=>linear*(1+0.04*((baseCost>=o?1:-1)+(count>=o?1:-1)+(conditional*1.1>=o?1:-1)+(310>=o?1:-1))),
                6=>Math.Min(linear,blend),
                _=>Math.Max(linear,blend)
            };
            if(o>linear+level*(stake-linear)) skip|=1<<j;
        }
        return skip;
    }

    public bool[] DecideDay(int day,IReadOnlyStudentHistory history)
    {
        int prev=0;
        if(day==1) prior=0;
        else for(int i=0;i<6;i++)
            if(history.Attended(day-1,(Subject)i) && history.WasAsked(day-1,(Subject)i)==true) prev|=1<<i;
        Span<double> odds=stackalloc double[6],cost=stackalloc double[6],ask=stackalloc double[6];
        graph.CupDay(day,prev,odds,cost,out double basic);
        graph.ReferenceCosts(day,ask);
        int skip=Decide(variant,prior,odds,cost,basic,ask);
        prior+=int.PopCount(skip);
        bool[] attend=new bool[6];
        for(int j=0;j<6;j++) attend[j]=(skip&(1<<j))==0;
        return attend;
    }
}
