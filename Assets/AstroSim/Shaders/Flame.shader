Shader "AstroSim/Flame" {
Properties { [HDR]_ColorA("Core",Color)=(6,5,4,1) [HDR]_ColorB("Edge",Color)=(3,1,0.2,1) _Power("Power",Float)=1 _Scroll("Scroll",Float)=3 _Soft("Soft",Float)=2 }
SubShader { Tags{"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="HDRenderPipeline"}
Pass { Blend One One, Zero One ZWrite Off Cull Off
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
float4 _ColorA,_ColorB; float _Power,_Scroll,_Soft;
struct a{float4 v:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;};
struct v2f{float4 p:SV_POSITION;float2 uv:TEXCOORD0;float3 n:TEXCOORD1;float3 w:TEXCOORD2;};
v2f vert(a i){v2f o;o.p=UnityObjectToClipPos(i.v);o.uv=i.uv;o.n=UnityObjectToWorldNormal(i.n);o.w=mul(unity_ObjectToWorld,i.v).xyz;return o;}
float h(float2 p){float3 q=frac(float3(p.xyx)*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
// Repeats every px cells around the flame and every 64 cells along it, so there is no seam and no precision loss
float n(float2 p,float px){float2 i=floor(p),f=p-i;f=f*f*f*(f*(f*6-15)+10);float x0=fmod(i.x,px),x1=fmod(i.x+1,px),y0=fmod(i.y+640,64),y1=fmod(i.y+641,64);return lerp(lerp(h(float2(x0,y0)),h(float2(x1,y0)),f.x),lerp(h(float2(x0,y1)),h(float2(x1,y1)),f.x),f.y);}
float4 frag(v2f i):SV_Target{
float3 V=normalize(_WorldSpaceCameraPos-i.w);float f=pow(saturate(abs(dot(normalize(i.n),V))),_Soft);
float t=i.uv.y,s=fmod(_Time.y*_Scroll,64);float ns=n(float2(i.uv.x*10,t*3-s),10)*.45+n(float2(i.uv.x*22+t*2,t*6-fmod(s*2,64)),22)*.33+n(float2(i.uv.x*46,t*11-fmod(s*3,64)),46)*.22;
float a=f*pow(saturate(1-t),1.6)*lerp(1,ns*1.75,saturate(.25+t*2.2))*smoothstep(0,.02,t);
return float4(lerp(_ColorA.rgb,_ColorB.rgb,saturate(t*1.7+(1-f)*.6))*a*_Power,0);}
ENDCG }}}
