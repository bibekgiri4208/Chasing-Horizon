Shader "Chasing Horizon/Harbour Joinery"
{
    Properties
    {
        [HideInInspector] _Shelter("Contact shade", 3D) = "black" {}
        [HideInInspector] _ShelterOrigin("Origin", Vector) = (0,0,0,0)
        [HideInInspector] _ShelterScale("Scale", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Shaders/LandscapeWeather.hlsl"
            TEXTURE3D(_Shelter); SAMPLER(sampler_Shelter);
            CBUFFER_START(UnityPerMaterial)
                float4 _ShelterOrigin, _ShelterScale;
            CBUFFER_END

            struct Input
            {
                float3 p:POSITION;
                half3 n:NORMAL;
                half4 color:COLOR;
                float2 panel:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct V
            {
                float4 p:SV_POSITION;
                float3 ws:TEXCOORD0;
                half3 n:TEXCOORD1;
                half4 color:COLOR;
                float2 panel:TEXCOORD2;
            };
            V Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V o;
                o.ws=TransformObjectToWorld(v.p);
                o.p=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(v.n);
                o.color=half4(SRGBToLinear(v.color.rgb),v.color.a);
                o.panel=v.panel;
                return o;
            }
            // World dimensions keep courses continuous across openings, adjacent
            // lots and all three levels of detail. Fade mortar below pixel size.
            half Courses(float2 uv,float2 footprint,float joint,bool stagger=true)
            {
                if(stagger) uv.x+=.5*fmod(abs(floor(uv.y)),2);
                float2 edge=abs(frac(uv)-.5);
                float2 dist=.5-edge;
                // Filter each axis separately. A grazing view can still
                // resolve the long joints when the cross joints have merged.
                float2 r=footprint*.93;
                float2 grout=smoothstep(-r,r,dist+joint)-smoothstep(-r,r,dist-joint);
                float2 visible=1-smoothstep(.13,.54,footprint);
                if(stagger) visible.x*=visible.y;
                grout=lerp(2*joint,grout,visible);
                half seed=frac(dot(frac(floor(uv)*float2(.754877,.56984)),float2(17.13,31.71)));
                float2 interior=smoothstep(0,footprint,dist)*visible;
                return 1+.21*(seed-.5)*interior.x*interior.y-.43*max(grout.x,grout.y);
            }
            // A pane reflects a common horizon across all the mullions.
            // Linen on the room side shifts behind the glass as the eye moves.
            half3 ShopGlass(float2 panel,half3 view,half3 n,half3 tint,half shadow)
            {
                float3 ray=reflect(-view,n);
                float side=ray.z*n.x-ray.x*n.z;
                float face=saturate(dot(n,view));
                float2 room=panel+float2(side,ray.y)*.34/max(face,.28);
                float curtain=abs(room.x)-.16*room.y;
                half folds=smoothstep(.24,.61,cos(27*room.x-3*room.y));
                half3 linen=lerp(half3(.61,.31,.17),half3(1,.76,.43),.56*folds+.44*saturate(room.y+.6));
                half3 inside=lerp(tint*.81,linen,smoothstep(.57,.61,curtain)*.74);
                float ridge=.025+.095*LandscapeWeatherNoise(float2(side*12,4))+
                            .04*LandscapeWeatherNoise(float2(side*51,3));
                float cloud=LandscapeWeatherNoise(float2(side*8,ray.y*19));
                half3 sky=lerp(half3(.54,.82,1),half3(.105,.38,.76),smoothstep(.1,.64,ray.y));
                sky=lerp(sky,half3(.91,.93,.94),.8*smoothstep(.58,.68,cloud)*smoothstep(.14,.23,ray.y));
                half3 outside=lerp(half3(.078,.155,.25),sky,smoothstep(ridge-.012,ridge+.012,ray.y));
                float slash=side-.46*ray.y;
                half gleam=1-smoothstep(.031,.041,abs(slash+.21));
                gleam+=.74*(1-smoothstep(.006,.013,abs(slash+.143)));
                half3 pane=lerp(inside,outside,.39+.49*Pow4(1-face));
                pane+=half3(.36,.44,.48)*gleam;
                return pane*(.77+.23*shadow)*lerp(.64,1,smoothstep(.01,.2,1-max(abs(panel.x),abs(panel.y))));
            }

            half3 PaintedSurface(uint finish,half3 pigment,half3 light,float2 uv,float2 fw,
                half3 n,half3 view,float2 panel,float2 panelWidth,half shadow,half wash,half fleck,inout half ink)
            {
                float blur=max(fw.x,fw.y);
                half brush=LandscapeWeatherNoise(uv*float2(2.7,6.3)+wash*.8);
                half dry=smoothstep(.61,.72,brush+.42*wash+.21*fleck);
                // Lot.Panel traverses the lower edge first. AlpineMesh assigns
                // that edge to V, so the horizontal pane coordinate is panel.y.
                if(finish==252)
                    return ShopGlass(panel.yx,view,n,pigment,shadow);
                if(finish==254 || finish==243) // lime and lapped siding
                {
                    ink=0;
                    pigment*=1+wash*half3(.14,.23,.31)+.12*dry+.12*fleck;
                    if(finish==243 && abs(n.y)<.7)
                    {
                        float y=uv.y*4.2;
                        float lip=frac(y);
                        float aa=max(fw.y*4.2,.008);
                        half seam=1-smoothstep(.018-aa,.018+aa,min(lip,1-lip));
                        half edge=1-smoothstep(.016-aa,.016+aa,abs(lip-.93));
                        pigment*=1+(.17*(lip-.5)-.61*seam+.3*edge)*(1-smoothstep(.12,.55,aa));
                    }
                }
                if(finish==246) // fired clay, recessed pale joints and a dark lower edge
                {
                    float2 pitch=float2(.34,.146);
                    float2 p=uv/pitch;
                    p.x+=.5*fmod(abs(floor(p.y)),2);
                    float2 edge=.5-abs(frac(p)-.5);
                    float2 aa=fw/pitch*.55;
                    float2 joint=smoothstep(float2(.018,.042)-aa,float2(.018,.042)+aa,edge);
                    half seed=LandscapeWeatherNoise(floor(p)*3.31);
                    half3 clay=pigment*(.71+.59*seed+.16*dry+.24*fleck);
                    clay*=.74+.26*smoothstep(.04,.21,frac(p.y));
                    half3 brick=lerp(half3(.57,.34,.24),clay,min(joint.x,joint.y));
                    pigment=lerp(brick,pigment,smoothstep(.14,.55,max(aa.x,aa.y)));
                    ink*=.38;
                }
                if(finish==253) // sawn faces: grain follows the longer panel axis
                {
                    float2 grain=panelWidth.x<panelWidth.y ? uv.yx : uv;
                    float t=grain.x+.019*wash+.011*sin(7*grain.y+grain.x);
                    half vein=LandscapeWeatherNoise(float2(62*t,grain.y*2));
                    pigment*=1+.33*wash+.18*dry+.53*(vein-.5)*(1-smoothstep(.01,.048,blur));
                    ink*=.65;
                }
                if(finish==250)
                {
                    pigment*=1+.27*wash+.14*dry+.13*fleck;
                    ink*=.36;
                }
                if(finish==248 || finish==247)
                {
                    float2 pitch=float2(.65,.36);
                    pigment*=Courses(uv/pitch,fw/pitch,.025)*(1+.29*wash+.28*fleck);
                    ink*=.23;
                }
                if(finish==245 || finish==241 || finish==240) // stretched awning
                {
                    pigment*=1.04-.12*panel.x*panel.x+.11*fleck;
                    ink=0;
                    light=lerp(light,half3(1.14,1.02,.93),.43);
                }
                if(finish==244) // Back of the hatch: two pools of amber lantern light.
                {
                    float2 delta=float2((abs(panel.y)-.68)*2.3,panel.x-.43);
                    half pool=1-smoothstep(.08,.98,length(delta));
                    light=light*.64+half3(.97,.54,.23)*(.15+.9*pool+.18*wash);
                    pigment*=.83+.24*brush;
                }
                if(finish==242)
                {
                    light+=half3(.38,.25,.13)*(.56+.54*n.y);
                    ink=0;
                }
                if(finish==249) light+=half3(1.2,.88,.49);
                if(finish==251) ink=0;
                return pigment*light;
            }
            // Signed panel coordinates run along and across the sawn board,
            // including on ramps and rotated house porches. A knot pulls the
            // growth lines around it. Filter the fine rings and recessed pins
            // independently as their footprints shrink towards the horizon.
            half3 DeckTimber(half3 pigment,float2 panel,float2 footprint,half wash,half fleck)
            {
                float seed=frac(pigment.r*47.13+pigment.g*21.2);
                float2 knot=(panel-float2(1.57*seed-.785,.83*sin(seed*49)))*float2(9,1.6);
                float r=dot(knot,knot);
                float along=panel.x*8+seed*97;
                float bend=.11*sin(along*1.5)+.048*sin(4*along)+knot.y/(1+5*r);
                float y=panel.y+bend;
                float px=max(footprint.x*9,footprint.y);
                half coarse=LandscapeWeatherNoise(float2(along*.57,y*3.6))-.5;
                half fine=sin(39*y+3*coarse)+.57*sin(87*y+4*coarse);
                half visible=1-smoothstep(.045,.34,px);
                half wood=1+.23*wash+.14*fleck+visible*(.41*coarse-.48*saturate(1-4*r));
                wood+=.085*fine*(1-smoothstep(.012,.067,px));
                // Darkened edges under the stringers and paired iron fixings.
                wood*=1-.29*smoothstep(.86,.99,abs(panel.x));
                float2 bolt=(abs(panel)-float2(.885,.48))*float2(19,1);
                float aa=max(.016,max(footprint.x*19,footprint.y)*.67);
                half pin=1-smoothstep(.103-aa,.103+aa,length(bolt));
                return lerp(pigment*wood,half3(.072,.052,.041),pin*(1-smoothstep(.07,.29,aa)));
            }
            half4 Frag(V i, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                half3 n=normalize(i.n)*IS_FRONT_VFACE(face,1,-1);
                float3 eye=_WorldSpaceCameraPos-i.ws;
                float range=length(eye);
                half3 view=eye/max(.001,range);
                uint finish=(uint)round(i.color.a*255);
                // Ease the narrow cut into the board as it falls below a
                // pixel. The geometric slope remains visible at the kerb.
                half bevel=smoothstep(5,16,range);
                if(finish==219) n=normalize(lerp(n,half3(0,1,0),bevel));
                Light key=GetMainLight(TransformWorldToShadowCoord(i.ws));
                half shadow=lerp(key.shadowAttenuation,1,GetMainLightShadowFade(i.ws));
                AmbientOcclusionFactor ao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.p));
                half ndl=dot(n,key.direction);
                float3 probe=(i.ws+n*.58+float3(0,.17,0)-_ShelterOrigin.xyz)*_ShelterScale.xyz;
                half enclosed=SAMPLE_TEXTURE3D_LOD(_Shelter,sampler_Shelter,probe,0).r;
                half contact=1-saturate((enclosed-.12)*1.14);
                // The shelter field covers deep recesses; reserve most of
                // the screen-space contact contrast for open faces and paths.
                half ambient=lerp(.38,1.,contact)*lerp(1.,ao.indirectAmbientOcclusion,.62+.33*contact);
                // Preserve the sun's filtered penumbra at eaves and columns.
                half penumbra=min(.49,.31+.42*fwidth(shadow));
                half keyBand=lerp(shadow,smoothstep(.49-penumbra,.49+penumbra,shadow),.47);
                half cloud=LandscapeCloudLight(i.ws,_Time.y);
                half3 base=i.color.rgb;
                float2 d=max(fwidth(i.panel),.00001);
                float2 inside=1-abs(i.panel);
                float2 pixels=inside/d;
                float rim=min(pixels.x,pixels.y);
                half close=1-smoothstep(22,65,range);
                // The panel coordinates belong to each physical face. Suppress
                // interior strokes on continuous stucco and curved mouldings.
                half ink=(1-smoothstep(.12,1.54,rim))*smoothstep(4,10,2/max(d.x,d.y))*close;
                // The body and hem of every awning use the same signed U
                // coordinate. Blend to a common thread colour at the seam.
                bool painted=finish>=224 && finish<=239;
                uint surface=painted ? finish+16 : finish;
                if(surface==240 || surface==241)
                {
                    half coverage=smoothstep(0,1.65,pixels.x);
                    half3 seam=painted ? half3(.91,.463,.311) : half3(.51,.397,.271);
                    base=lerp(seam,base,coverage);
                    ink=0;
                }
                float2 uv=abs(n.y)>.72 ? i.ws.xz : float2(abs(n.x)>.71 ? i.ws.z : i.ws.x,i.ws.y);
                float2 fw=max(fwidth(uv),.0001);
                float blur=max(fw.x,fw.y);
                half wash=LandscapeWeatherNoise(uv*.86+13.4)-.5;
                half fleck=(LandscapeWeatherNoise(uv*12.8)-.5)*(1-smoothstep(.018,.095,blur));
                [branch] if(painted)
                {
                    // Same three values and thresholds as Touge's paddock in SakuraParking.
                    half3 form=lerp(half3(.39,.44,.62),half3(.77,.82,.96),smoothstep(-.16,-.08,ndl));
                    form=lerp(form,half3(1.23,1.14,.98),smoothstep(.42,.50,ndl));
                    half3 cel=lerp(half3(.32,.37,.53),form,keyBand);
                    cel*=lerp(half3(.66,.76,.92),1,smoothstep(.58,1.,cloud));
                    cel*=lerp(.53,1.,ambient)*lerp(1.,ao.directAmbientOcclusion,keyBand);
                    half3 paint=PaintedSurface(surface,base,cel,uv,fw,n,view,i.panel,d,keyBand,wash,fleck,ink);
                    paint*=lerp(.11,1.,saturate(key.color*.9));
                    return half4(lerp(paint,half3(.017,.013,.038)+paint*.09,ink*.87),1);
                }
                half band=.16*smoothstep(-.13,-.025,ndl)+.47*smoothstep(.075,.16,ndl)+.37*smoothstep(.52,.61,ndl);
                half3 sky=lerp(half3(.145,.123,.134),half3(.48,.61,.86),n.y*.5+.5);
                sky*=lerp(half3(.69,.78,1.02),half3(1.1,1.05,1.),smoothstep(-.42,.35,ndl));
                half3 direct=half3(1.04,.87,.63)*lerp(saturate(ndl),band,.86)*keyBand*ao.directAmbientOcclusion;
                half3 light=sky*ambient+direct*cloud*lerp(.68,1.,contact);
                // Warm pavement bounce into the cool shadow band.
                half bounce=(1-saturate(n.y))*ambient*saturate((9-i.ws.y)*.19);
                light+=half3(.118,.074,.042)*bounce*lerp(.63,1.,cloud);
                light*=lerp(.08,1.,saturate(key.color*.9));
                half3 result=base*light;
                [branch] if(finish==223)
                {
                    result=DeckTimber(base,i.panel,d,wash,fleck)*light;
                    ink*=.28;
                }
                if(finish==219)
                {
                    result*=lerp(.41,.97,bevel);
                    ink=0;
                }
                if(finish==222) ink=0; // continuous rope
                if(finish==221 || finish==220) // stringers and pilings
                {
                    float2 axis=finish==220 ? float2(i.ws.y,i.ws.x+i.ws.z) :
                        float2(i.ws.x,abs(n.y)>.72 ? i.ws.z : i.ws.y);
                    half grain=LandscapeWeatherNoise(axis*float2(1.8,28)+wash)-.5;
                    result*=1+.35*wash+.12*fleck+.33*grain*(1-smoothstep(.024,.083,blur));
                    if(finish==220) result*=lerp(half3(.31,.46,.54),1,smoothstep(.12,.72,i.ws.y+.18*wash));
                    ink*=.54;
                }
                if(finish==254) // limewash, warm ground splash and pale sun bleaching
                {
                    half stain=1-smoothstep(4.15,5.65,i.ws.y+wash*.49);
                    half stroke=LandscapeWeatherNoise(uv*float2(3,1.7))-.5;
                    result*=1+half3(.17,.22,.27)*wash+.105*stroke+.16*fleck-stain*half3(.14,.18,.21);
                    ink=0;
                }
                if(finish==218) // continuous square-cut quay flags
                {
                    float2 pitch=float2(.68,.78);
                    half flags=Courses(uv/pitch,fw/pitch,.017,false);
                    result*=(1+1.24*(flags-1))*(1+.18*wash+.15*fleck);
                    ink=0;
                }
                if(finish==217 || finish==216 || finish==215) // gutter and drain slots
                {
                    half shade=1;
                    if(finish!=215)
                    {
                        float t=finish==217 ? uv.y*20 : i.panel.x*3.5;
                        float slot=abs(frac(t)-.5);
                        float aa=finish==217 ? fw.y*14 : d.x*2.45;
                        half cover=1-smoothstep(.21-aa,.21+aa,slot);
                        cover=lerp(cover,.42,smoothstep(.2,.55,aa));
                        half grate=1-smoothstep(.28-fw.y,.28+fw.y,abs(frac(uv.y/5.5)-.5)*5.5);
                        shade-=.69*(finish==217 ? grate : 1)*cover;
                    }
                    if(finish==217) result*=shade;
                    else
                    {
                        float aa=max(.044,d.y);
                        half channel=smoothstep(.353-aa,.353+aa,i.panel.y);
                        result=lerp(result,half3(.145,.153,.141)*light*shade,channel);
                        result*=1+.18*wash+.16*fleck;
                    }
                    ink=0;
                }
                if(finish==248 || finish==247)
                {
                    float2 pitch=finish==247 ? float2(.68,.36) : float2(.85,.46);
                    half tile=Courses(uv/pitch,fw/pitch,.019);
                    result*=1+.24*wash+.19*fleck;
                    result*=lerp(1,tile,finish==247 ? 1. : .66);
                    ink*=finish==247 ? 0 : .32;
                }
                if(finish==253) // sawn cedar with staggered boards and winding grain
                {
                    float t=uv.x+.02*sin(uv.y*2.2+uv.x)+.035*wash;
                    half grain=sin(118*t)+.63*sin(239*t+3*wash);
                    half board=Courses(uv/float2(.215,3.48),fw/float2(.215,3.48),.021);
                    result*=board*(1+.077*grain*(1-smoothstep(.006,.023,blur))+.27*wash+.16*fleck);
                    ink*=.66;
                }
                if(finish==252) // sky, horizon, and a soft room-side shadow at the frame
                {
                    half3 r=reflect(-view,n);
                    half skyBand=smoothstep(-.08,.32,r.y);
                    half3 glass=lerp(base*.48,half3(.29,.58,.81),skyBand);
                    glass+=half3(.045,.074,.094)*smoothstep(-.02,.04,r.y+.035*wash);
                    // Streaks move across adjacent panes as a single reflection.
                    float t=r.y+.51*(r.z*n.x-r.x*n.z);
                    half ribbon=smoothstep(.08,.092,t)-smoothstep(.141,.16,t);
                    ribbon+=.6*(smoothstep(.169,.175,t)-smoothstep(.187,.195,t));
                    glass+=half3(.092,.114,.129)*ribbon;
                    half rebate=smoothstep(0,.32,min(inside.x,inside.y));
                    result=(glass*(.58+.39*keyBand)+base*light*.26)*(.53+.47*rebate)*lerp(.56,1.,ambient);
                    result+=half3(.14,.19,.21)*Pow4(1-saturate(dot(view,n)));
                    result*=lerp(.13,1.,saturate(key.color*.9));
                }
                if(finish==251) // individual leaves and petals
                {
                    result=base*(light+.14*saturate(-ndl)+.055);
                    ink=0;
                }
                if(finish==250) // ceramic caps and folded metal
                {
                    result*=1+.21*wash+.085*fleck;
                    if(abs(n.y)>.36 && abs(n.y)<.98)
                    {
                        float2 roof=abs(n.x)>abs(n.z) ? i.ws.zx : i.ws.xz;
                        result*=lerp(1,Courses(roof/float2(.39,.31),blur/float2(.39,.31),.028),.74);
                    }
                    half spec=saturate(dot(n,SafeNormalize(view+key.direction)));
                    result+=.14*smoothstep(.939,.956,spec)*shadow*ambient;
                    ink*=.24;
                }
                if(finish==249) result+=base*.55;
                return half4(lerp(result,half3(.006,.009,.017),ink*.79),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
