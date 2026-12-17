namespace CsTask.StrategyLab;
public class G:ISkipStrategy{
    int[,]w=new int[6,64];
    int y;
    public string Name=>"G";
    public bool[]DecideDay(int d,IReadOnlyStudentHistory h){
        int j=0,m,q=0,t,p;
        var b=new bool[6];
        var x=int.PopCount;
        for(;j<6;j++)
            q|=h.WasAsked(d-1,(Subject)j)==true?1<<j:0;
        for(;j-->0;b[j]=p>0|t<<d<=9e3&d<14|t<1)
            for(t=p=0,m=64;m-->1;p+=x(q&m)%2*w[j,m])
                t+=w[j,m]=d<2?168>>x(m)*3&7:w[j,m]*(~(x(y&m)^q>>j)&1);
        y=q;
        return b;
    }
}