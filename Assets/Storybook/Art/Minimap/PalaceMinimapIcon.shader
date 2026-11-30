Shader "Storybook/Palace Minimap Icon"
{
    Properties
    {
        _MainTex ("Icon", 2D) = "white" {}
        _CompletedTint ("Completed tint", Color) = (1, 1, 1, 1)
        _CompletedBrightness ("Completed brightness", Range(0, 1)) = 0.82
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            half4 _CompletedTint;
            half _CompletedBrightness;

            struct IconVertex
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half completed : TEXCOORD1;
            };

            IconVertex vert(appdata_full v)
            {
                IconVertex output;
                output.position = UnityObjectToClipPos(v.vertex);
                output.uv = v.texcoord.xy;
                output.completed = v.color.r;
                return output;
            }

            half4 frag(IconVertex input) : SV_Target
            {
                half4 icon = tex2D(_MainTex, input.uv);
                half gray = dot(icon.rgb, half3(.2126, .7152, .0722));
                half3 completed = gray * _CompletedBrightness * _CompletedTint.rgb;
                return half4(lerp(icon.rgb, completed, input.completed), icon.a);
            }
            ENDCG
        }
    }
}
