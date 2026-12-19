// Animated fog-of-war mist for Transit Empire.
// Written without pipeline-specific includes so it renders under both URP (as an
// SRPDefaultUnlit pass) and the built-in pipeline. Used on a SpriteRenderer: the sprite's
// alpha is the fog mask, a tiling noise texture adds slow drifting wisps.
Shader "TransitEmpire/Mist"
{
    Properties
    {
        [PerRendererData] _MainTex ("Fog Mask", 2D) = "white" {}
        _NoiseTex ("Noise", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [PerRendererData] _NoiseScale ("Noise Scale", Float) = 6
        [PerRendererData] _NoiseOffset ("Noise Offset (xy) and Axis Scale (zw)", Vector) = (0, 0, 1, 1)
        _Drift ("Drift Speed", Vector) = (0.006, 0.003, -0.004, 0.005)
        _Strength ("Wisp Strength", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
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

            sampler2D _MainTex;
            sampler2D _NoiseTex;
            fixed4 _Color;
            float _NoiseScale;
            float4 _NoiseOffset;
            float4 _Drift;
            float _Strength;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 mask = tex2D(_MainTex, i.uv);
                float t = _Time.y;
                // Offset and scale come per sprite, so the wisps stay locked to the world however
                // large the mask is and wherever it starts.
                float2 nuv = i.uv * _NoiseScale * _NoiseOffset.zw + _NoiseOffset.xy;
                float n1 = tex2D(_NoiseTex, nuv + _Drift.xy * t).a;
                float n2 = tex2D(_NoiseTex, nuv * 1.9 + _Drift.zw * t).a;
                float wisps = (n1 * 0.6 + n2 * 0.4);
                fixed4 c = mask * i.color;
                c.rgb = lerp(c.rgb, c.rgb + 0.06, wisps);
                c.a *= saturate(1.0 - _Strength + wisps * _Strength * 1.6);
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
