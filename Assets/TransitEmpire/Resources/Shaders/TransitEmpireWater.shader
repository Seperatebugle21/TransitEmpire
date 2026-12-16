// Moonlit glints on open water. _MainTex alpha is a sea mask (1 = deep water); two scrolling
// noise layers multiply into sparse sharp highlights that drift like light on swell.
// Additive, so it only ever brightens the painted ocean underneath.
Shader "TransitEmpire/Water"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sea Mask", 2D) = "white" {}
        _NoiseTex ("Noise", 2D) = "white" {}
        _Color ("Glint Colour", Color) = (0.75,0.86,0.92,1)
        _Scale ("Noise Scale", Float) = 18
        _Speed ("Drift", Vector) = (0.004, 0.0025, -0.003, 0.0035)
        _Sharpness ("Sharpness", Float) = 7
        _Strength ("Strength", Float) = 0.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off
        ZWrite Off
        Lighting Off
        Blend SrcAlpha One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _NoiseTex;
            fixed4 _Color;
            float _Scale, _Sharpness, _Strength;
            float4 _Speed;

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
                float mask = tex2D(_MainTex, i.uv).a;
                float t = _Time.y;
                float2 uv = i.uv * float2(_Scale * 1.6, _Scale);
                float a = tex2D(_NoiseTex, uv + _Speed.xy * t).a;
                float b = tex2D(_NoiseTex, uv * 1.37 + _Speed.zw * t).a;
                float glint = pow(saturate(a * b * 2.2), _Sharpness);
                fixed4 c = i.color;
                c.a *= glint * mask * _Strength;
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
