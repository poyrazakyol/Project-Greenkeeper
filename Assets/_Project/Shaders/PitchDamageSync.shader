// Visual damage/health sync (M.6): copies the CPU grid's health and damage
// (uploaded as a 212x140 linear RG8 texture holding raw 0-100 bytes: R =
// health, G = damage) into RT_GrassState.G and .A. ColorMask GA leaves the
// mower's fine height (R) and the moisture channel (B) untouched. Same
// encoding as GrassStateEncoding / the night re-seed; bilinear sampling of
// the coarse grid gives soft cell edges. Plain built-in blit shader.
Shader "Greenkeeper/PitchDamageSync"
{
    Properties
    {
        _MainTex ("Health (R) / Damage (G), raw 0-100 bytes", 2D) = "black" {}
        _ByteScale ("Byte Scale", Float) = 2.55
    }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        ColorMask GA
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _ByteScale; // 255/100: sampled v = b/255, target = b/100

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 s = tex2D(_MainTex, i.uv).rg;
                float health01 = saturate(s.r * _ByteScale);
                float damage01 = saturate(s.g * _ByteScale);
                return float4(0.0, health01, 0.0, damage01);
            }
            ENDCG
        }
    }
}
