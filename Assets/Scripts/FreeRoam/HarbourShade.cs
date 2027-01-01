using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class FreeRoamWorld
{
    // World-space proximity to enclosing surfaces. Stamp the major masses
    // once, independently of which LOD is visible. The shader looks outward
    // from each face to distinguish a bare wall from a sheltered recess.
    private sealed class HarbourShade
    {
        private const int W=336,H=44,D=912;
        private const float Cell=.5f;
        private static readonly Vector3 Origin=new(-468,2,-386);
        private readonly byte[] field=new byte[W*H*D];

        internal void Stamp(Bounds bounds,float weight)
        {
            var c=(bounds.center-Origin)/Cell-Vector3.one*.5f;
            var e=bounds.extents/Cell;
            const float radius=3.25f;
            var lo=Vector3Int.FloorToInt(c-e-Vector3.one*radius);
            var hi=Vector3Int.CeilToInt(c+e+Vector3.one*radius);
            for(int z=Max(0,lo.z);z<=Min(D-1,hi.z);z++)
            for(int y=Max(0,lo.y);y<=Min(H-1,hi.y);y++)
            {
                float dy=Max(0,Abs(y-c.y)-e.y),dz=Max(0,Abs(z-c.z)-e.z);
                float span=radius*radius-dy*dy-dz*dz;
                if(span<=0) continue;
                int row=W*(y+z*H);
                for(int x=Max(0,lo.x);x<=Min(W-1,hi.x);x++)
                {
                    float dx=Max(0,Abs(x-c.x)-e.x);
                    float t=Max(0,span-dx*dx)/(radius*radius);
                    int v=field[row+x];
                    field[row+x]=(byte)(v+(255-v)*weight*t*t);
                }
            }
        }

        internal Texture3D Bind(Material paint)
        {
            var texture=new Texture3D(W,H,D,TextureFormat.R8,false) {
                name="Harbour contact shade",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp };
            texture.SetPixelData(field,0);
            texture.Apply(false,true);
            paint.SetTexture("_Shelter",texture);
            paint.SetVector("_ShelterOrigin",Origin);
            paint.SetVector("_ShelterScale",new Vector4(1/(W*Cell),1/(H*Cell),1/(D*Cell),0));
            return texture;
        }
    }

    private sealed partial class HarbourKit
    {
        internal readonly List<(Bounds bounds,float weight)> shade=new();
        private void Shelter(Lot f,float w,float h,float d,float weight)
        {
            if(Near) shade.Add((new Bounds(f.centre,(f.front.x==0 ? new Vector3(w,h,d) : new Vector3(d,h,w))*f.scale),weight));
        }
    }
}
