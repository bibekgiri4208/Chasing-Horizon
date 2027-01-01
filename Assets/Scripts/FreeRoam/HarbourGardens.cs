using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    private sealed partial class HarbourKit
    {
        private static readonly Color32 Laurel=new(75,125,67,251), Tea=new(136,167,66,251),
            Petal=new(245,124,123,251);
        internal readonly List<Matrix4x4> flowers=new();
        private void Street(float width,float drive=100,bool corner=false)
        {
            // The sidewalk shares the building's mesh but must keep its full
            // street dimensions. Undo the plot transform about the paving top.
            float inv=1/plotScale;
            var street=Root.Scaled(inv,QuayLevel);
            Box(street,0,-.111f,.72f,width-.014f,.32f,12.42f,Stone);
            float cut=corner ? .83f : 0;
            Box(street,cut*.5f,-.092f,8.14f,width-.028f-cut,.35f,2.41f,Basalt);
            if(!Detail) return;
            int n=RoundToInt(width/.78f);
            float pitch=width/n;
            float start=6.98f*plotScale;
            int rows=RoundToInt((9.04f-start)/.686f);
            float depth=(9.04f-start)/rows;
            for(int i=0;i<n;i++)
            {
                float x=pitch*(i+.5f)-width*.5f;
                bool ramp=Abs(x-drive*plotScale)<1.52f*plotScale;
                for(int j=0;j<rows;j++)
                    Box(street,x,.09f,start+(j+.5f)*depth,pitch-.012f,.058f,depth-.012f,
                        Tone(Paver,.987f+.023f*Sin(13*i+67*j)));
                if(corner && i==0)
                {
                    Beam(street.At(-width*.5f,.084f,8.81f),street.At(-width*.5f+pitch,.084f,9.104f),
                        Up,.078f*inv,.205f*inv,Stone);
                    continue;
                }
                Box(street,x,ramp ? .035f : .087f,9.104f,pitch-.01f,.085f,.221f,Stone);
                Box(street,x,.019f,9.27f,pitch-.007f,.041f,.14f,Basalt);
                if(!Near || i%7!=2) continue;
                for(int k=-5;k<=5;k++)
                    Box(street,x+k*.049f,.048f,9.27f,.022f,.017f,.133f,SteelBlue);
            }
        }
        private void GardenWall(Lot f,float length)
        {
            Box(f,0,.376f,0,length,.69f,.31f,Stone);
            Box(f,0,.728f,0,length-.64f,.1f,.39f,Basalt);
            Slats(f.Offset(0,.77f,0),length-.4f,.52f,.131f,Chestnut);
            Box(f,0,1.3f,0,length,.082f,.155f,Walnut);
            if(length>3)
            {
                // Opaque backing where the narrow screen meets the bright steps.
                Box(f,-length*.5f+.81f,1.02f,-.061f,1.12f,.51f,.062f,Walnut);
            }
            foreach(int s in new[]{-1,1})
            {
                Box(f,s*(length*.5f-.16f),.78f,0,.39f,1.45f,.43f,Lime);
                Box(f,s*(length*.5f-.16f),1.53f,0,.52f,.116f,.55f,Tile);
            }
        }
        private void Lantern(Lot f,float r,Color32 c)
        {
            Round(f.At(0,-1.33f*r,0),f.At(0,1.35f*r,0),r*.63f,r*.63f,Ink);
            Round(f.At(0,-1.12f*r,0),f.At(0,-.61f*r,0),r*.68f,r,c,12,false);
            Round(f.At(0,-.61f*r,0),f.At(0,.61f*r,0),r,r,c,12,false);
            Round(f.At(0,.61f*r,0),f.At(0,1.12f*r,0),r,r*.68f,c,12,false);
            Round(f.At(0,1.34f*r,0),f.At(0,3.16f*r,0),.018f,.018f,Ink);
            if(Near)
                for(int j=-2;j<=2;j++)
                    Round(f.At(0,j*.28f*r,0),f.At(0,j*.28f*r+.009f,0),r+.004f,r+.004f,Tone(c,.74f),12,false);
        }
        private void GardenLight(Lot f)
        {
            Round(f.centre,f.At(0,.24f,0),.48f,.29f,Basalt);
            Round(f.At(0,.23f,0),f.At(0,1.04f,0),.18f,.146f,Stone);
            Round(f.At(0,1,0),f.At(0,1.19f,0),.23f,.4f,Basalt);
            Box(f,0,1.4f,0,.41f,.44f,.41f,Milk);
            for(int i=-1;i<=1;i+=2)
            for(int j=-1;j<=1;j+=2)
                Box(f,i*.216f,1.4f,j*.216f,.076f,.48f,.076f,Stone);
            Round(f.At(0,1.61f,0),f.At(0,1.87f,0),.58f,.107f,Basalt);
            Round(f.At(0,1.85f,0),f.At(0,2.01f,0),.12f,.04f,Stone);
        }
        private void Flowers(Lot f,float length)
        {
            if(!Near) return;
            int n=CeilToInt(length/.269f);
            for(int i=0;i<n;i++)
            {
                var p=f.At(length*((i+.5f)/n-.5f),0,.038f*Sin(i*3));
                flowers.Add(Matrix4x4.TRS(p,Quaternion.Euler(0,137.5f*i,0),Vector3.one*(.87f+.16f*Sin(i*11))));
            }
        }
        private void Trough(Lot f,float length)
        {
            Box(f,0,.2f,0,length,.4f,.54f,Copper);
            Box(f,0,.396f,0,length+.06f,.094f,.61f,Chestnut);
            Box(f,0,.451f,0,length-.07f,.04f,.47f,Laurel);
            Flowers(f.Offset(0,.46f,0),length-.09f);
        }
        internal Mesh CropMesh(bool grain)
        {
            if(!grain) return FlowerMesh();
            var straw=new Color32(225,174,67,251);
            var ear=new Color32(255,214,100,251);
            int stems=Near ? 13 : 6;
            for(int i=0;i<stems;i++)
            {
                var dir=Radial(i*2.4f);
                var right=Vector3.Cross(dir,Up);
                var root=dir*(.05f+.21f*(i%4)/3)-Up*.035f;
                var tip=root+Up*(.86f+.13f*Sin(21*i))+dir*.088f;
                var width=right*(Near ? .015f : .035f);
                Quad(root-width,root+width,tip+width*.48f,tip-width*.48f,straw);
                var head=tip+Up*.185f+dir*.067f;
                var side=right*(Near ? .035f : .061f);
                var middle=Vector3.Lerp(tip,head,.45f);
                Quad(tip,middle+side,head,middle-side,ear);
                if(!Near) continue;
                Tri(middle-side,head,middle+dir*.032f,ear);
                Tri(middle+side,middle+dir*.032f,head,straw);
                for(int j=-1;j<=1;j+=2)
                {
                    var start=Vector3.Lerp(root,tip,.42f+.13f*j);
                    var bend=start+dir*(.112f*j)+Up*.201f;
                    var point=bend+dir*(.145f*j)+Up*(.071f*Cos(i));
                    var blade=Tone(Tea,1.04f+.13f*Sin(i));
                    Tri(start,bend+width*2,bend-width*2,blade);
                    Tri(bend-width*2,bend+width*2,point,blade);
                }
            }
            return Build("Barley");
        }
        internal Mesh FlowerMesh()
        {
            for(int i=0;i<5;i++)
            {
                var dir=Radial(2.39f*i);
                var tip=dir*.116f+Up*(.27f+.076f*Sin(i*5));
                var basePoint=dir*.048f-Up*.036f;
                if(Near) Round(basePoint,tip,.009f,.005f,Laurel,4,false);
                else
                {
                    var side=Vector3.Cross(Up,dir)*.084f;
                    Tri(basePoint-side,tip,basePoint+side,Laurel);
                    Quad(tip-side,tip+dir*.092f+Up*.044f,tip+side,tip-dir*.081f,i%2==0 ? Petal : Milk);
                    continue;
                }
                for(int j=0;j<3;j++)
                {
                    var side=Radial(2.09f*j+i);
                    var a=Vector3.Lerp(basePoint,tip,.22f);
                    var b=a+side*.154f+Up*.105f;
                    var fold=(a+b)*.5f+Up*.043f;
                    var normal=Vector3.Cross(Up,side)*.042f;
                    Tri(a,b,fold+normal,Tea);
                    Tri(a,fold-normal,b,Laurel);
                }
                for(int j=0;j<5;j++)
                {
                    var edge=Radial(j*2*PI/5+i);
                    var right=Vector3.Cross(Up,edge)*.027f;
                    var p=tip+edge*.048f+Up*.019f;
                    Quad(tip-right*.3f,p-right,p+right,tip+right*.3f,i%2==0 ? Petal : Milk);
                }
                Round(tip,tip+Up*.024f,.019f,.013f,Saffron,5);
            }
            return m.ToMesh("Harbour garden • five flower stems");
        }
    }
}
