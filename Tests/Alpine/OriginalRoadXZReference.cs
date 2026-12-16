using System;
using System.Collections.Generic;
using UnityEngine;

// Frozen horizontal generator from b9ff8cf, before watershed/connector planning.
// Do NOT change this fixture to make a new road design pass.
public sealed class OriginalRoadXZReference
{
    public readonly List<Vector2> Samples=new List<Vector2>();
    private readonly int seed;
    private int nextCell;
    private double nextCellZ;
    private double originX,originZ;
    public OriginalRoadXZReference(int seed) {this.seed=seed;}
    public void AppendCell()
    {
        var random=new System.Random(unchecked(seed*397^nextCell*7919));
        float side=random.Next(2)==0?-1f:1f;
        float radius=12f+(float)random.NextDouble()*3f;
        float entryRadius=12f+(float)random.NextDouble()*2f;
        float entryAngle=(55f+(float)random.NextDouble()*10f)*Mathf.Deg2Rad;
        double zBase=nextCellZ;
        var points=new List<Vector2>(512){Vector2.zero};
        float heading=0;
        Turn(side*entryAngle,entryRadius);
        Turn(-side*entryAngle*2,entryRadius);
        Turn(side*entryAngle,entryRadius);
        Turn(side*Mathf.PI,radius);
        Turn(-side*Mathf.PI,radius);
        float linkAngle=(80f+(float)random.NextDouble()*7f)*Mathf.Deg2Rad;
        float shift=Mathf.Abs(points[points.Count-1].x)*.5f;
        float low=8f,high=30f;
        var trial=new List<Vector2>(128);
        for(int iteration=0;iteration<16;iteration++)
        {
            float testRadius=(low+high)*.5f;
            trial.Clear();trial.Add(Vector2.zero);
            Vector2 p=AppendTurn(trial,Vector2.zero,0,linkAngle,testRadius);
            p=AppendTurn(trial,p,linkAngle,-linkAngle,testRadius);
            if(Mathf.Abs(p.x)<shift)low=testRadius;else high=testRadius;
        }
        float linkRadius=(low+high)*.5f;
        for(int link=0;link<2;link++)
        {
            Turn(-side*linkAngle,linkRadius);
            Turn(side*linkAngle,linkRadius);
        }
        Vector2 aligned=points[points.Count-1];
        aligned.x=0;points[points.Count-1]=aligned;
        float exitAngle=(54f+(float)random.NextDouble()*10f)*Mathf.Deg2Rad;
        Turn(-side*exitAngle,entryRadius);
        Turn(side*exitAngle*2,entryRadius);
        Turn(-side*exitAngle,entryRadius);
        aligned=points[points.Count-1];
        aligned.x=0;points[points.Count-1]=aligned;
        nextCellZ+=aligned.y;
        points=Resample(points);
        int first=Samples.Count;
        for(int i=0;i<points.Count;i++)
        {
            if(first>0&&i==0)continue;
            Vector2 p=points[i];
            Samples.Add(new Vector2((float)(p.x-originX),(float)(zBase+p.y-originZ)));
        }
        nextCell++;
        void Turn(float angle,float turnRadius)
        {
            AppendTurn(points,points[points.Count-1],heading,angle,turnRadius);
            heading+=angle;
        }
    }
    public void Shift(Vector2 offset)
    {
        originX+=offset.x;originZ+=offset.y;
        for(int i=0;i<Samples.Count;i++)Samples[i]-=offset;
    }
    private static List<Vector2> Resample(List<Vector2> source)
    {
        const float step=1.25f;
        var result=new List<Vector2>(source.Count+8){source[0]};
        float carry=0;
        for(int i=1;i<source.Count;i++)
        {
            Vector2 a=source[i-1],delta=source[i]-a;
            float length=delta.magnitude;
            while(length>.00001f&&carry+length>=step)
            {
                a+=delta*((step-carry)/length);
                result.Add(a);delta=source[i]-a;length=delta.magnitude;carry=0;
            }
            carry+=length;
        }
        Vector2 end=source[source.Count-1];
        float remainder=Vector2.Distance(result[result.Count-1],end);
        if(remainder<.5f&&result.Count>1)result[result.Count-1]=end;
        else if(remainder>.0001f)result.Add(end);
        return result;
    }
    private static Vector2 AppendTurn(List<Vector2> points,Vector2 start,float heading,float angle,float radius)
    {
        const float transfer=3f;
        float sweep=Mathf.Abs(angle),length=radius*sweep+transfer;
        int steps=Mathf.CeilToInt(length/1.25f);
        Vector2 p=start;
        for(int i=1;i<=steps;i++)
        {
            float s=(i-.5f)*length/steps,phase;
            if(s<transfer)
            {
                float u=s/transfer;
                phase=transfer/radius*(u*u*u-.5f*u*u*u*u);
            }
            else if(s>length-transfer)
            {
                float u=(length-s)/transfer;
                phase=sweep-transfer/radius*(u*u*u-.5f*u*u*u*u);
            }
            else phase=(s-transfer*.5f)/radius;
            float direction=heading+Mathf.Sign(angle)*phase;
            p+=new Vector2(Mathf.Sin(direction),Mathf.Cos(direction))*(length/steps);
            points.Add(p);
        }
        return p;
    }
}
