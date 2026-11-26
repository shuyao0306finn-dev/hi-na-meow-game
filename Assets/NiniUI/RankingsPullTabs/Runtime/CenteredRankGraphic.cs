using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.RankingsPullTabs
{
    // Centers the actual ink bounds of the entire string, independent of font side bearings.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CenteredRankGraphic:MaskableGraphic
    {
        public Font font;
        public string Value {get;private set;}="N";
        public string RenderText {get;private set;}="N";
        public Rect InkBounds {get;private set;}
        public float VisibleFontSize {get;private set;}
        public readonly List<Vector2> InkVertices=new List<Vector2>();
        public override Texture mainTexture=>font&&font.material?font.material.mainTexture:Texture2D.whiteTexture;
        readonly TextGenerator generator=new TextGenerator();
        bool atlasDirty;
        protected override void OnEnable(){base.OnEnable();Font.textureRebuilt+=FontChanged;}
        protected override void OnDisable(){Font.textureRebuilt-=FontChanged;base.OnDisable();}
        void FontChanged(Font changed){if(changed==font){atlasDirty=true;}}
        void LateUpdate(){if(atlasDirty){atlasDirty=false;generator.Invalidate();SetVerticesDirty();SetMaterialDirty();}}
        public void SetValue(string value){Value=value;SetVerticesDirty();SetMaterialDirty();}
        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();InkVertices.Clear();if(!font||string.IsNullOrEmpty(Value))return;
            const int size=36;
            var settings=new TextGenerationSettings{font=font,color=Color.white,fontSize=size,fontStyle=FontStyle.Normal,lineSpacing=1,scaleFactor=1,generationExtents=new Vector2(100000,1000),textAnchor=TextAnchor.MiddleCenter,horizontalOverflow=HorizontalWrapMode.Overflow,verticalOverflow=VerticalWrapMode.Overflow,richText=false};
            // Extremely long ranks keep every digit inside the badge; wrap whole digits into
            // centered lines rather than truncating or shrinking a single line beyond readability.
            RenderText=Value;
            if(Value.Length>26)
            {
                var lines=new List<string>();for(int i=0;i<Value.Length;i+=24)lines.Add(Value.Substring(i,Mathf.Min(24,Value.Length-i)));
                RenderText=string.Join("\n",lines);
            }
            generator.Populate(RenderText,settings);var vertices=generator.verts;
            Vector2 min=new Vector2(float.PositiveInfinity,float.PositiveInfinity),max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            var valid=new List<int>();
            for(int i=0;i+3<vertices.Count;i+=4)
            {
                if(Mathf.Abs(vertices[i].position.x-vertices[i+2].position.x)<.001f||Mathf.Abs(vertices[i].position.y-vertices[i+2].position.y)<.001f)continue;
                valid.Add(i);for(int j=0;j<4;j++){Vector2 p=vertices[i+j].position;min=Vector2.Min(min,p);max=Vector2.Max(max,p);}
            }
            if(valid.Count==0)return;
            Vector2 center=(min+max)/2,extent=max-min;
            float diagonal=Mathf.Sqrt(extent.x*extent.x+extent.y*extent.y);
            float scale=Mathf.Min(1,Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)*.88f/diagonal);
            VisibleFontSize=size*scale;InkBounds=new Rect(-extent*scale/2,extent*scale);
            foreach(int i in valid)
            {
                var quad=new UIVertex[4];
                for(int j=0;j<4;j++){quad[j]=vertices[i+j];Vector2 p=((Vector2)quad[j].position-center)*scale;quad[j].position=new Vector3(p.x,p.y,0);quad[j].color=color;InkVertices.Add(p);}
                helper.AddUIVertexQuad(quad);
            }
        }
    }
}
