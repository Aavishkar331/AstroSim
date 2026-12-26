Shader "AstroSim/Smoke" {
Properties { _MainTex("Tex",2D)="white"{} _Bright("Bright",Float)=1 }
SubShader { Tags{"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="HDRenderPipeline"}
Pass { Blend SrcAlpha OneMinusSrcAlpha, Zero One ZWrite Off Cull Off
CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex; float _Bright;
struct a{float4 v:POSITION;float4 c:COLOR;float2 uv:TEXCOORD0;};
struct v2f{float4 p:SV_POSITION;float4 c:COLOR;float2 uv:TEXCOORD0;};
v2f vert(a i){v2f o;o.p=UnityObjectToClipPos(i.v);o.uv=i.uv;o.c=i.c;return o;}
float4 frag(v2f i):SV_Target{float4 t=tex2D(_MainTex,i.uv);return float4(i.c.rgb*t.rgb*_Bright,i.c.a*t.a);}
ENDCG }}}