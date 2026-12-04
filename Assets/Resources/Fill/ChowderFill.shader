// Chowder-style fill: the inside of the stone shows a pattern pinned to the screen, not to the world. The stone's
// edges move with the camera; the pattern inside them doesn't, like a window onto a still backdrop.
// Pattern pixels are the size of art pixels (8 per cell at the current zoom), so it matches the pixel art.
// Drawn on the Fill tilemap by Levels.ChowderFill. Built-in render pipeline.
Shader "PixelClimb/ChowderFill"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Pattern ("Pattern", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "CanUseSpriteAtlas" = "True" }
        Cull Off
        ZWrite Off
        Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _Pattern;
            float4 _Pattern_TexelSize;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 screen : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screen = ComputeScreenPos(o.pos);
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 screen = i.screen.xy / i.screen.w * _ScreenParams.xy;
                // Screen pixels per art pixel: screen height / (cells on screen * 8 px per cell).
                float artPx = max(1.0, _ScreenParams.y / (unity_OrthoParams.y * 2.0 * 8.0));
                float2 p = floor(screen / artPx);
                fixed4 c = tex2D(_Pattern, (p + 0.5) * _Pattern_TexelSize.xy);
                c.a *= i.color.a;
                return c;
            }
            ENDCG
        }
    }
}
