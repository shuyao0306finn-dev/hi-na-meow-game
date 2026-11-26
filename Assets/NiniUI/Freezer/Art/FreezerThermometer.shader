Shader "NiniUI/FreezerThermometer"
{
 Properties
 {
  [PerRendererData] _MainTex ("Texture",2D)="white" {}
  _Color ("Tint",Color)=(1,1,1,1)
  _Progress ("Scroll progress",Range(0,1))=0
  _StencilComp ("Stencil Comparison",Float)=8
  _Stencil ("Stencil ID",Float)=0
  _StencilOp ("Stencil Operation",Float)=0
  _StencilWriteMask ("Stencil Write Mask",Float)=255
  _StencilReadMask ("Stencil Read Mask",Float)=255
  _ColorMask ("Color Mask",Float)=15
 }
 SubShader
 {
  Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True"}
  Stencil {Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask]}
  Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
  Blend SrcAlpha OneMinusSrcAlpha ColorMask [_ColorMask]
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
   #include "UnityCG.cginc"
   #include "UnityUI.cginc"
   struct appdata {float4 vertex:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
   struct v2f {float4 vertex:SV_POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;float4 world:TEXCOORD1;};
   sampler2D _MainTex;float4 _Color,_ClipRect;float _Progress;
   v2f vert(appdata v){v2f o;o.world=v.vertex;o.vertex=UnityObjectToClipPos(v.vertex);o.color=v.color*_Color;o.uv=v.uv;return o;}
   fixed4 frag(v2f i):SV_Target
   {
    fixed4 col=tex2D(_MainTex,i.uv);
    // Preserve the artist's contour and bulb; repaint only the liquid inside the tube.
    if(i.uv.x>.38&&i.uv.x<.72&&i.uv.y>.12&&i.uv.y<.985&&col.a>.5)
    {
     bool blue=col.b>col.r+.03&&col.g>col.r+.02&&max(col.r,max(col.g,col.b))>.55;
     if(blue)col.rgb=fixed3(1,1,.95);
     float wobble=sin(i.uv.y*173)*.006+sin(i.uv.y*317)*.004;
     if(i.uv.x>.47+wobble&&i.uv.x<.59+wobble&&i.uv.y<.12+_Progress*.86&&col.r>.7)
      col.rgb=lerp(fixed3(.2,.9,1),fixed3(.5,.58,1),saturate((i.uv.y-.12)/.86));
    }
    col*=i.color;
    #ifdef UNITY_UI_CLIP_RECT
    col.a*=UnityGet2DClipping(i.world.xy,_ClipRect);
    #endif
    return col;
   }
   ENDCG
  }
 }
}
