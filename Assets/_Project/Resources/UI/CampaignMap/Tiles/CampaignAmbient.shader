/* CampaignFlame.png generated from PixelFX fire/torch.
MIT License

Copyright (c) 2026 Patch
Copyright (c) 2026 Hugo Duprez

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
*/
Shader "Crownless/CampaignAmbient"
{
    Properties
    {
        _MainTex ("Trees", 2D) = "white" {}
        _Fire ("Torch frames", 2D) = "black" {}
        _StartTime ("Sector start", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Fire;
            float _StartTime;
            struct Input
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                float4 motion : TEXCOORD1; // kind, phase, speed, travel
                float2 corner : TEXCOORD2;
                half4 color : COLOR;
            };
            struct Output
            {
                float4 position : SV_POSITION;
                float3 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            Output vert(Input v)
            {
                Output o;
                float t = floor((_Time.y - _StartTime) * 15) / 15;
                float kind = v.motion.x;
                float seed = v.motion.y;
                float cycle = frac(t * v.motion.z + seed);
                float wave = t * 1.75 + seed * 6.283;
                float2 p = v.position.xy;
                o.color = v.color;
                o.uv = float3(v.uv, kind);
                if (kind < 0.5) // sway most at the crown, anchor the roots
                {
                    p.x += (sin(wave) + 0.32 * sin(wave * 2.3)) * v.corner.y * v.motion.w;
                }
                else if (kind < 1.5) // PixelFX torch: 10 columns, 6 rows
                {
                    float f = floor(cycle * 60);
                    o.uv.xy = (float2(fmod(f,10), 5-floor(f/10)) + v.uv) / float2(10,6);
                }
                else if (kind > 4.5)
                {
                    o.color.a *= 0.62 + 0.28*sin(wave*2) + 0.10*sin(wave*5);
                }
                else
                {
                    o.color.a *= saturate(min(cycle,1-cycle) * 5);
                    p.y += cycle * v.motion.w;
                    if (kind < 2.5) // leaf or petal: roll and drift
                    {
                        p.x += 18*sin(wave) + 28*cycle + v.corner.x * (cos(wave*2)-1);
                        p.y += 4*cos(wave*2) + v.corner.x * sin(wave);
                    }
                    else if (kind < 3.5) // ember or firefly
                    {
                        p.x += 5*sin(wave*1.7);
                        o.color.a *= 0.7 + 0.3*sin(wave*3);
                    }
                    else // current
                        p.x += sin(wave*2);
                }
                o.position = UnityObjectToClipPos(float3(p,0));
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                if (i.uv.z < 0.5) return tex2D(_MainTex,i.uv.xy) * i.color;
                if (i.uv.z < 1.5) return tex2D(_Fire,i.uv.xy) * i.color;
                if (i.uv.z > 4.5)
                {
                    float2 p = i.uv.xy * 2 - 1;
                    half fade = saturate(1-dot(p,p));
                    i.color.a *= fade * fade;
                }
                if (i.uv.z < 2.5)
                {
                    float2 a = abs(i.uv.xy - 0.5);
                    i.color.a *= step(a.x + a.y, 0.67);
                    i.color.rgb *= i.uv.y < 0.5 ? 0.73 : 1;
                }
                return i.color;
            }
            ENDHLSL
        }
    }
}
