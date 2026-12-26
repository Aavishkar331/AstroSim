Shader "AstroSim/Earth" {
Properties { _Day("Day",2D)="black"{} _Night("Night",2D)="black"{} _Clouds("Clouds",2D)="black"{} _Hi("Region",2D)="black"{} _CHi("Region clouds",2D)="black"{} _CLum("Region cloud light",2D)="black"{} }
SubShader { Tags{"Queue"="Transparent-90" "RenderType"="Transparent" "RenderPipeline"="HDRenderPipeline"}
Pass { Blend One OneMinusSrcAlpha, Zero One ZWrite Off Cull Off ZTest LEqual
CGPROGRAM
#pragma target 5.0
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _Day,_Night,_Clouds,_Hi,_CHi,_CLum;
float3 _ERt,_EUp,_EFw,_SunDir; float _AltKm,_Fade,_EExp,_CloudT;
static const float R=6378.1;
struct v2f{float4 p:SV_POSITION;float3 d:TEXCOORD0;};
v2f vert(float4 v:POSITION){v2f o;o.p=UnityObjectToClipPos(v);o.d=mul(unity_ObjectToWorld,v).xyz-_WorldSpaceCameraPos;return o;}
float h3(float3 p){p=frac(p*0.3183099+0.1);p*=17;return frac(p.x*p.y*p.z*(p.x+p.y+p.z));}
float vn(float3 x){float3 i=floor(x),f=frac(x);f=f*f*(3-2*f);return lerp(lerp(lerp(h3(i),h3(i+float3(1,0,0)),f.x),lerp(h3(i+float3(0,1,0)),h3(i+float3(1,1,0)),f.x),f.y),lerp(lerp(h3(i+float3(0,0,1)),h3(i+float3(1,0,1)),f.x),lerp(h3(i+float3(0,1,1)),h3(i+float3(1,1,1)),f.x),f.y),f.z);}
// Band limited noise: octaves smaller than a pixel fade out, so nothing shimmers
float fbm(float3 e,float scaleKm,int oct,float pix){float a=.5,s=0,w=0;float3 p=e*(R/scaleKm);float wl=scaleKm;for(int i=0;i<oct;i++){float k=saturate(wl/(pix*2.5)-.6);s+=a*lerp(.5,vn(p),k);w+=a;p=p.yzx*2.03+7.1;wl*=.49;a*=.56;}return s/w;}
float2 uvOf(float3 e){return float2(atan2(e.z,e.x)*0.15915494+.5,asin(clamp(e.y,-1,1))*0.31830989+.5);}
// Regional maps: ground 0-90 E 0-90 N, clouds photographed on 16 May 2021 over 0-100 E, 20 S-70 N
float edge(float2 q,float w){float2 a=smoothstep(0,w,q)*smoothstep(0,w,1-q);return a.x*a.y;}
float2 uvG(float2 uv){return (uv-.5)*float2(4,2);} float2 uvC(float2 uv){return float2((uv.x-.5)*3.6,((uv.y*180-90)+20)/90);}
float cloudAt(float3 e,float2 uv,float2 gx,float2 gy,float pix,int oct){
 float2 qc=uvC(uv); float wc=edge(qc,.06); float hi=0; if(wc>0){ float2 k=float2(3.6,2); float fine=(fbm(e+(fbm(e,2.6,3,pix)-.5)*.0002,6.5,6,pix)-.5); hi=tex2Dgrad(_CHi,qc+(fbm(e,3,2,pix)-.5)*.00022,gx*k,gy*k).r; float nearK=saturate((.9-pix)/.7); hi=saturate(hi+fine*lerp(2.4,5.5,nearK)*hi*(1-hi)); hi=lerp(hi,smoothstep(.12,.8,hi),nearK); if(wc>=.999) return hi; }
 float2 wp=(float2(fbm(e,260,3,pix),fbm(e.zxy,260,3,pix))-.5)*.012;
 float c=tex2Dgrad(_Clouds,uv+wp,gx,gy).r; float n=fbm(e+wp.xyx*.4,60,oct,pix); n=saturate((n-.5)*1.45+.5);
 float big=smoothstep(.06,.75,c); return lerp(saturate((big*1.2+(n-.5)*1.7*smoothstep(0,.4,big+.07)-.2)*1.3),hi,wc);}
float4 frag(v2f i):SV_Target{
 float3 d=normalize(i.d); float mu=-d.y,b=(R+_AltKm)*mu,c=_AltKm*(2*R+_AltKm),q=b*b-c; if(b<=0||q<=0) discard;
 float t=c/(b+sqrt(q)); float3 n=normalize(float3(d.x*t,(R+_AltKm)+d.y*t,d.z*t)); float3 e=normalize(n.x*_ERt+n.y*_EUp+n.z*_EFw);
 float cv=saturate(dot(n,-d)); float pix=max(.02,t*.0011/max(cv,.06));
 float3 ex=ddx(e),ey=ddy(e); float r2=max(e.x*e.x+e.z*e.z,1e-5); float2 gx=float2((e.x*ex.z-e.z*ex.x)/r2*.15915494,ex.y/sqrt(r2)*.31830989),gy=float2((e.x*ey.z-e.z*ey.x)/r2*.15915494,ey.y/sqrt(r2)*.31830989); gx=clamp(gx,-.05,.05);gy=clamp(gy,-.05,.05);
 float2 uv=uvOf(e); float3 day=tex2Dgrad(_Day,uv,gx,gy).rgb; float2 qg=uvG(uv); float wg=edge(qg,.05); if(wg>0) day=lerp(day,tex2Dgrad(_Hi,qg,gx*float2(4,2),gy*float2(4,2)).rgb,wg); float2 qc=uvC(uv); float wc=edge(qc,.06); float3 L=-_SunDir; float nl=dot(n,L);
 float lum=dot(day,float3(.3,.6,.1)); float water=saturate((day.b-day.r*1.35)*38)*saturate((.11-lum)*20);
 float dn=fbm(e,9,5,pix); day*=lerp(lerp(.72,.86,wg)+lerp(.56,.28,wg)*dn,1,water); day=lerp(day*1.18,day*.75+float3(.0012,.0055,.0095),water); day=lerp(day,dot(day,float3(.3,.59,.11)).xxx,water*.22);
 float3 Lt=L-n*nl; float3 Le=Lt.x*_ERt+Lt.y*_EUp+Lt.z*_EFw; float day01=smoothstep(-.07,.22,nl);
 float cl=cloudAt(e,uv,gx,gy,pix,6); float3 e2=normalize(e+Le*(7/R)/max(nl,.22)); float sh=cloudAt(e2,uvOf(e2),gx,gy,pix*3,3); float3 e3=normalize(e+Le*(3.2/R)); float cs=cloudAt(e3,uvOf(e3),gx,gy,pix,5);
 float am=1/(max(nl,0)+.045); float3 T=exp(-float3(.055,.125,.30)*am); float3 sun=T*max(nl,0)*1.12+float3(.012,.018,.03)*day01;
 float3 col=day*sun*(1-.62*sh*(1-cl));
 float3 H=normalize(L-d); float nh=saturate(dot(n,H)); float rip=.75+.5*fbm(e,14,3,pix); float gl=pow(nh,900)*3.2+pow(nh,120)*.42*rip+pow(nh,24)*.05; col+=water*(1-sh*.8)*gl*T*saturate(nl*3)*(.35+.65*pow(1-cv,3));
 float relief=saturate(.70+(cl-cs)*1.5)*(.72+.42*fbm(e,16,4,pix)); if(wc>0){ float lm=tex2Dgrad(_CLum,qc,gx*float2(3.6,2),gy*float2(3.6,2)).r; float rl=lerp(.42,1.02,smoothstep(.42,.985,lm)); rl*=saturate(.92+(cl-cs)*.9); relief=lerp(relief,rl,wc); } float nk=saturate((1.3-pix)/1.1); if(nk>0) relief*=lerp(1,.62+.76*fbm(e+(fbm(e,1.7,3,pix)-.5)*.00016,3.6,6,pix),nk); float3 cc=(T*(max(nl,0)*.93+.05*day01)*relief+float3(.012,.017,.028)*day01); col=lerp(col,cc,lerp(smoothstep(.02,1.,cl)*.93,smoothstep(0,.9,cl)*.97,wc));
 float nt=1-smoothstep(-.12,.06,nl); float li=tex2Dgrad(_Night,uv,gx,gy).r; li=saturate(li-.05); col+=nt*(1-cl*.8)*(li*li*2.2+li*.12)*float3(1,.66,.32)*.55+nt*float3(.0006,.0009,.0016)*(1+cl*3);
 // Air between the camera and the ground
 float va=1/(cv+.055); float3 ext=exp(-float3(.018,.043,.105)*va); float3 sky=float3(.20,.375,.70)*(.6+.4*dot(d,L)*dot(d,L)); float3 tw=lerp(float3(.9,.42,.2),1,smoothstep(-.02,.28,nl)); col=col*ext+sky*tw*(1-ext)*smoothstep(-.12,.25,nl)*.62;
 float a=_Fade*smoothstep(.0,.045,cv); return float4(max(col,0)*_EExp*a,a);}
ENDCG }}}
