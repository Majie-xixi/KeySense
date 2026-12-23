namespace KeySense.Engine;

internal record Edit(int Target,int Actual,char Kind);

// Suffix costs allow a left-to-right walk that keeps the first matching repeated letter.
internal static class Alignment
{
    internal static List<Edit> Compare(string goal,string typed,bool partial)
    {
        int n=goal.Length,m=typed.Length;
        var score=new int[n+1,m+1];
        int Cost(int i,int j)=> i>n || j>m ? 100000000 : score[i,j];
        for(int i=n;i>=0;i--)
        for(int j=m;j>=0;j--)
        {
            if(j==m) score[i,j]=partial ? 100*Math.Abs(m-i) : (n-i)*10000;
            else if(i==n) score[i,j]=(m-j)*10000;
            else if(goal[i]==typed[j]) score[i,j]=Cost(i+1,j+1);
            else score[i,j]=Math.Min(10001+Cost(i+1,j+1),
                10000+Math.Min(Cost(i+1,j),Cost(i,j+1)));
        }
        List<Edit> result=[];
        for(int i=0,j=0;j<m || (!partial && i<n);)
        {
            if(i<n && j<m && goal[i]==typed[j]) result.Add(new(i++,j++,'='));
            else if(score[i,j]==10001+Cost(i+1,j+1)) result.Add(new(i++,j++,'x'));
            else if(score[i,j]==10000+Cost(i+1,j)) result.Add(new(i++,j,'-'));
            else result.Add(new(i,j++,'+'));
        }
        return result;
    }
}

