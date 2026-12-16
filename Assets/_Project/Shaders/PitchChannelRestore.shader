// Save restore (M.8): writes a saved single-channel RHalf texture (today's
// fine grass height, RT_GrassState.R) back into RT_GrassState after the
// load-time re-seed. ColorMask R leaves health/moisture/damage (G/B/A, rebuilt
// from the CPU grid) untouched. Point sampling at identical resolution copies
// the half values bit-exactly. Plain built-in blit shader.
Shader "Greenkeeper/PitchChannelRestore"
{
    Properties
    {
        _MainTex ("Saved height (R)", 2D) = "black" {}
    }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        ColorMask R
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex; // point-filtered by the caller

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
                // Point sample at texel centres of an equal-size target: exact copy.
                return float4(tex2D(_MainTex, i.uv).r, 0.0, 0.0, 0.0);
            }
            ENDCG
        }
    }
}
