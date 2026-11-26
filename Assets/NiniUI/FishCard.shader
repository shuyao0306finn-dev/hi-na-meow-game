Shader "NiniUI/FishCard" {
Properties {
 [PerRendererData] _MainTex("Texture",2D)="white"{}
 _Selected("Selected",Float)=0
 _CardUV("Card UV bounds",Vector)=(0,0,1,1)
 _StencilComp("Stencil Comparison",Float)=8
 _Stencil("Stencil ID",Float)=0
 _StencilOp("Stencil Operation",Float)=0
 _StencilWriteMask("Stencil Write Mask",Float)=255
 _StencilReadMask("Stencil Read Mask",Float)=255
 _ColorMask("Color Mask",Float)=15
}
SubShader {
 Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane"}
 Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
 Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
 Blend SrcAlpha OneMinusSrcAlpha ColorMask [_ColorMask]
 Pass { CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct appdata {float4 vertex:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
 struct v2f {float4 vertex:SV_POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
 sampler2D _MainTex;float _Selected;float4 _CardUV;
 v2f vert(appdata v){v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.color=v.color;o.uv=v.uv;return o;}
 fixed4 frag(v2f i):SV_Target {
  fixed4 c=tex2D(_MainTex,i.uv);float2 uv=(i.uv-_CardUV.xy)/(_CardUV.zw-_CardUV.xy);
  if(_Selected>.5){
   float3 original=c.rgb;
   #ifndef UNITY_COLORSPACE_GAMMA
   original=LinearToGammaSpace(original);
   #endif
   bool edge=uv.x<.065||uv.x>.935||uv.y<.065||uv.y>.935;
   if(edge&&max(original.r,max(original.g,original.b))<.48)original=float3(193,108,49)/255;
   else if(distance(original,float3(.914,.906,.874))<.12)original=float3(236,222,189)/255;
   #ifndef UNITY_COLORSPACE_GAMMA
   original=GammaToLinearSpace(original);
   #endif
   c.rgb=original;
  }else c.rgb*=i.color.rgb;
  c.a*=i.color.a;return c;
 }
 ENDCG }
}
}
