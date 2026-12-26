Shader "AstroSim/Sea" {
SubShader { Tags{"Queue"="Geometry+10" "RenderType"="Opaque" "RenderPipeline"="HDRenderPipeline"}
CGINCLUDE
#pragma target 5.0
#include "UnityCG.cginc"
float4 _SeaOff; float3 _SunDir; float _EExp,_SeaT,_SeaFade;
float h2(float2 p){float3 q=frac(float3(p.xyx)*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
// Value noise with its slope
float3 nd(float2 x){float2 i=floor(x),f=x-i,u=f*f*f*(f*(f*6-15)+10),du=30*f*f*(f*(f-2)+1);float a=h2(i),b=h2(i+float2(1,0)),c=h2(i+float2(0,1)),d=h2(i+1);float k=a-b-c+d;return float3(a+(b-a)*u.x+(c-a)*u.y+k*u.x*u.y,du*(float2(b-a,c-a)+k*u.yx));}
// Many crossing waves with sharp crests and wide troughs. Returns height and slope; waves smaller than a pixel turn into roughness
float3 waves(float2 p,int n,float pix,out float lost){float3 s=0;lost=0;float wl=74;float2 q=p;for(int i=0;i<n;i++){float a=i*2.39996+.6*sin(i*4.1);a=lerp(a,.8,.35);float2 d=float2(cos(a),sin(a));float k=6.28318/wl,am=wl*(.0085+.0045*frac(i*.618)),v=saturate(wl/(pix*2.2)-.7);float ph=dot(d,q)*k+_SeaT*sqrt(9.81*k)+i*5.13;float e=exp(sin(ph)-1),g=am*k*cos(ph)*e;s.x+=am*(e-.46)*v;s.yz+=d*g*v;q+=d*g*wl*.16;lost+=am*am*k*k*.12*(1-v*v);wl*=.775;}return s;}
struct v2f{float4 p:SV_POSITION;float3 w:TEXCOORD0;};
v2f vert(float4 v:POSITION){v2f o;float3 w=mul(unity_ObjectToWorld,v).xyz;float r=length(v.xz);float l;w.y+=waves(w.xz+_SeaOff.xy,8,max(.5,r*.07),l).x*saturate(1.5-r/500)*1.1;o.w=w;o.p=mul(UNITY_MATRIX_VP,float4(w,1));return o;}
void cut(v2f i){float r=length(i.w.xz)/56000;float a=(1-smoothstep(.45,1,r))*_SeaFade;float d=frac(52.9829189*frac(dot(floor(i.p.xy)+5.588238*fmod(_Time.y*60,64),float2(.06711056,.00583715))));clip(a-d-.002);}
ENDCG
Pass { Name "DepthForwardOnly" Tags{"LightMode"="DepthForwardOnly"} ZWrite On Cull Off
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
float4 frag(v2f i):SV_Target{cut(i);return float4(.5,.5,1,.05);}
ENDCG }
Pass { Name "ForwardOnly" Tags{"LightMode"="ForwardOnly"} ZWrite On ZTest LEqual Cull Off
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
float3 sky(float3 d,float3 L){float y=max(d.y,.0);float3 c=lerp(float3(.50,.62,.74),float3(.07,.17,.38),pow(y,.45));float s=saturate(dot(d,L));return c*.62+float3(1,.8,.55)*pow(s,24)*.35;}
float4 frag(v2f i):SV_Target{
 cut(i); float3 V=_WorldSpaceCameraPos-i.w;float dist=length(V);V/=dist;float pix=dist*.0011/max(sqrt(saturate(V.y)),.12);float lost;float3 s=waves(i.w.xz+_SeaOff.xy,24,pix,lost);
 float2 g=nd((i.w.xz+_SeaOff.xy)/900+3).xx; float gust=lerp(.65,1.25,g.x)*lerp(.8,1.2,nd((i.w.xz+_SeaOff.xy)/210).x); s.yz*=gust; float3 n=normalize(float3(-s.y,1,-s.z)); float3 L=-_SunDir;
 float nv=max(dot(n,V),.02),s2=.0011+lost*gust*gust; float F=.02+.98*pow(1-nv,5)/(1+9*sqrt(s2)); float3 R=reflect(-V,n);R.y=abs(R.y);R=normalize(R+float3(0,sqrt(s2)*.6,0));
 float day=smoothstep(-.05,.25,L.y); float3 body=float3(.0035,.021,.043)+float3(.002,.03,.032)*saturate(s.x*.8+.3)*pow(saturate(1-V.y),.7); float3 c=body*(.25+L.y)*1.25+sky(R,L)*F;
 float3 H=normalize(V+L);float hz=max(dot(float3(0,1,0),H),.05);float2 sl=-H.xz/hz-(-n.xz/n.y);float D=exp(-dot(sl,sl)/(2*s2))/(6.2832*s2*hz*hz*hz*hz);float FH=.02+.98*pow(1-saturate(dot(V,H)),5);float gl=min(FH*D/(4*max(V.y,.08)),14);c+=float3(1,.86,.66)*gl*saturate(L.y*3)*.85;
 float2 q=i.w.xz+_SeaOff.xy;float fm=smoothstep(.76,.93,nd(q/19+float2(_SeaT*.09,0)).x*.55+nd(q/4.3-_SeaT*.13).x*.3+nd(q/1.1).x*.15+s.x*.22);c=lerp(c,float3(.62,.68,.72)*(.3+L.y),fm*.6*saturate(1.6-pix*.7));
 return float4(max(c*day,0)*_EExp,1);}
ENDCG }
}}
