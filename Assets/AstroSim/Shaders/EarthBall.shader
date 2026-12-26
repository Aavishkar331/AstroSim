Shader "AstroSim/EarthBall" {
Properties { _Day("Day",2D)="black"{} _Clouds("Clouds",2D)="black"{} }
SubShader { Tags{"Queue"="Geometry+5" "RenderType"="Opaque" "RenderPipeline"="HDRenderPipeline"}
CGINCLUDE
#pragma target 5.0
#include "UnityCG.cginc"
sampler2D _Day,_Clouds; float3 _SunDir; float _EExp;
struct v2f{float4 p:SV_POSITION;float3 n:TEXCOORD0;float3 o:TEXCOORD1;float3 w:TEXCOORD2;};
v2f vert(float4 v:POSITION){v2f o;o.p=UnityObjectToClipPos(v);o.o=v.xyz;o.w=mul(unity_ObjectToWorld,v).xyz;o.n=mul((float3x3)unity_ObjectToWorld,v.xyz);return o;}
ENDCG
Pass { Tags{"LightMode"="DepthForwardOnly"} ZWrite On
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
float4 frag(v2f i):SV_Target{return float4(.5,.5,1,.05);}
ENDCG }
Pass { Tags{"LightMode"="ForwardOnly"} ZWrite On
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
float4 frag(v2f i):SV_Target{
 float3 n=normalize(i.n),e=normalize(i.o),V=normalize(_WorldSpaceCameraPos-i.w),L=-_SunDir;float2 uv=float2(atan2(e.z,e.x)*.15915494+.5,asin(clamp(e.y,-1,1))*.31830989+.5);
 float3 c=tex2Dlod(_Day,float4(uv,0,3)).rgb*1.3;float cl=smoothstep(.1,.8,tex2Dlod(_Clouds,float4(uv,0,1)).r);c=lerp(c,.85,cl);float nl=dot(n,L),nv=saturate(dot(n,V));c*=smoothstep(-.06,.5,nl)*1.05;c+=float3(.16,.36,.85)*pow(1-nv,2.6)*smoothstep(-.1,.4,nl)*.9;return float4(c*_EExp,1);}
ENDCG }
}}
