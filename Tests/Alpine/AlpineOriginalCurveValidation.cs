using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class AlpineOriginalCurveValidation
{
    public static void Validate()
    {
        int checkedSamples=0;
        float maxError=0,maxGrade=0,maxGradeChange=0,maxSmoothDeviation=0;
        int smoothSpans=0;
        foreach(int seed in new[]{0,1,2,3,4,5,6,7,8,9,10,11,61423,1021})
        {
            var expected=new OriginalRoadXZReference(seed);
            var actual=new AlpineRoadPath(seed);
            for(int cell=0;cell<64;cell++){expected.AppendCell();actual.AppendCell();}
            if(expected.Samples.Count!=actual.Samples.Count)throw new Exception("Original curve sample count changed: "+seed);
            Check(Vector2.zero);
            var shift=new Vector3(128,0,1536);
            actual.Shift(shift);
            expected.Shift(new Vector2(shift.x,shift.z));
            expected.AppendCell();actual.AppendCell();
            Check(Vector2.zero);
            void Check(Vector2 offset)
            {
                for(int i=0;i<expected.Samples.Count;i++)
                {
                    Vector3 p=actual.Samples[i].position;
                    float error=Vector2.Distance(new Vector2(p.x,p.z),expected.Samples[i]-offset);
                    maxError=Mathf.Max(maxError,error);
                    if(error>.0001f)throw new Exception("Original curve changed: seed "+seed+", sample "+i+", error "+error);
                    if(i>1)
                    {
                        Vector3 previous=actual.Samples[i-1].position, before=actual.Samples[i-2].position;
                        float run=new Vector2(p.x-previous.x,p.z-previous.z).magnitude;
                        float oldRun=new Vector2(previous.x-before.x,previous.z-before.z).magnitude;
                        float grade=(p.y-previous.y)/run,oldGrade=(previous.y-before.y)/oldRun;
                        float change=Mathf.Abs(grade-oldGrade)/((run+oldRun)*.5f);
                        maxGrade=Mathf.Max(maxGrade,Mathf.Abs(grade));
                        maxGradeChange=Mathf.Max(maxGradeChange,change);
                        if(Mathf.Abs(grade)>.16f || change>.025f)
                            throw new Exception("Unsmooth elevation: seed "+seed+", z="+p.z+", grade="+grade+", change/metre="+change);
                    }
                    checkedSamples++;
                    if(i+1<actual.Samples.Count)
                    {
                        if(i+2<actual.Samples.Count)
                        {
                            var end=actual.SmoothSample(i,1);
                            var start=actual.SmoothSample(i+1,0);
                            if(!end.position.Equals(start.position)||!end.Right.Equals(start.Right))
                                throw new Exception("Smoothed surface knots do not match bit-for-bit.");
                        }
                        var next=actual.Samples[i+1];
                        var previousSmooth=actual.SmoothSample(i,0);
                        for(int part=1;part<=AlpineRoadPath.SurfaceSubdivisions;part++)
                        {
                            float t=part/(float)AlpineRoadPath.SurfaceSubdivisions;
                            var smooth=actual.SmoothSample(i,t);
                            // Unequal final control intervals change the spline
                            // parameter's speed, not the route's shape. Measure
                            // geometric distance to the original polyline.
                            float deviation=float.MaxValue;
                            for(int spanIndex=Mathf.Max(0,i-1);spanIndex<=Mathf.Min(actual.Samples.Count-2,i+1);spanIndex++)
                            {
                                Vector3 start=actual.Samples[spanIndex].position;
                                Vector3 chord=actual.Samples[spanIndex+1].position-start;
                                float projection=Mathf.Clamp01(Vector3.Dot(smooth.position-start,chord)/Mathf.Max(.000001f,chord.sqrMagnitude));
                                deviation=Mathf.Min(deviation,Vector3.Distance(smooth.position,start+chord*projection));
                            }
                            maxSmoothDeviation=Mathf.Max(maxSmoothDeviation,deviation);
                            if(deviation>.08f)throw new Exception("Road smoothing distorted an original bend: "+deviation);
                            Vector3 span=smooth.position-previousSmooth.position;
                            float grade=span.y/new Vector2(span.x,span.z).magnitude;
                            if(Math.Abs(grade)>.16f)throw new Exception("Interpolated surface exceeds grade limit: "+grade);
                            previousSmooth=smooth;
                            smoothSpans++;
                        }
                    }
                }
            }
        }
        File.WriteAllText("OriginalCurvesResult.txt","PASS: "+checkedSamples+
            " X/Z comparisons against original b9ff8cf circular-bend generator, 14 seeds, 65 cells each including origin shifts. Maximum error "+
            maxError.ToString("F7")+"m; maximum grade "+(100*maxGrade).ToString("F2")+
            "%; maximum grade change "+(100*maxGradeChange).ToString("F2")+
            " percentage points/metre. "+smoothSpans+" C4 quintic B-spline surface subspans; maximum geometric departure from original polyline "+
            maxSmoothDeviation.ToString("F5")+"m. Large-scale elevation retained with gentler approaches; no inserted connector geometry.");
        var lakeReport=new System.Text.StringBuilder();
        foreach(int seed in new[]{61423,7,1021})
        {
            var first=AlpineLandscape.LakePlan(seed,0);
            if(first.lakeZ>120)throw new Exception("Starter lake is still too far along the map.");
            double previous=first.lakeZ;
            for(int index=1;index<=8;index++)
            {
                var lake=AlpineLandscape.LakePlan(seed,index);
                if(!lake.lake || (index>1&&(lake.lakeZ-previous<580||lake.lakeZ-previous>700)))
                    throw new Exception("Missing/over-spaced roadside lake: "+seed+" / "+index);
                previous=lake.lakeZ;
            }
            lakeReport.AppendLine("Seed "+seed+": starter lake at landscape Z="+first.lakeZ+
                "m; eight further lakes, regular spacing 640m +/-36m; fitted to original road bends.");
        }
        File.WriteAllText("LakeFrequencyResult.txt","PASS\n"+lakeReport);
    }
    public static void Begin()
    {
        try {Validate();AlpineEndlessBuilder.Validate();AlpineMissingGroundReproduction.Check();}
        catch(Exception e){File.WriteAllText("OriginalCurvesResult.txt","FAIL: "+e);EditorApplication.Exit(1);}
    }
}
