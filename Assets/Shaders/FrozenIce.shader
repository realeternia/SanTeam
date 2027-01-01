// Buff 切材质通用着色器（由原 FrozenIce/BuffFrozen 扩展而来，材质仍引用本 Shader 的 GUID）：
// BuffConfig「切材质」列指向 Resources/Materials 下的材质，切材质时 Chess 会把原英雄头像拷入 _MainTex，
// _FrostOffset 按单位随机设置，_FloatOffset 由 Chess 同步浮空抬升高度。
// _EffectMode 选择表现模式：
//   0 冰冻（原 FrozenIce 逻辑，BuffFrozen） 1 火焰(BuffFlame)  2 雷电(BuffThunder)
//   3 石甲(BuffStoneArmor)  4 霸气(BuffMajesty)  5 生命链接(BuffLifeLink)
//   6 中毒(BuffPoison)  7 连锁(BuffLock)  8 失准致盲(BuffBlind)
Shader "Custom/FrozenIce"
{
    Properties
    {
        _MainTex ("英雄头像", 2D) = "white" {}
        _TexAlpha ("冰化程度", Range(0, 1)) = 0.85

        // ---- 通用 Buff 覆盖层参数（模式 1~8 使用） ----
        _EffectMode ("效果模式(0冰 1火 2雷 3石甲 4霸气 5生命链接 6毒 7锁 8失准)", Float) = 0
        _EffectStrength ("效果强度", Range(0, 1)) = 0.65
        _EffectSpeed ("动画速度", Range(0, 10)) = 1
        _EffectScale ("纹样密度", Range(0.5, 20)) = 4
        _PrimaryColor ("主色调", Color) = (1, 1, 1, 1)
        _SecondaryColor ("辅色调", Color) = (1, 1, 1, 1)

        // ---- 冰晶 / 凹凸 ----
        _FrostTex ("冰晶/高度贴图 (RGB)", 2D) = "white" {}
        _FrostTiling ("冰晶密度", Range(0.1, 8)) = 2
        _FrostOffset ("冰晶偏移", Vector) = (0, 0, 0, 0)
        _BumpScale ("凹凸强度", Range(0, 50)) = 12

        // ---- 冰体外观 ----
        _IceColor ("冰体色调", Color) = (0.62, 0.82, 1, 1)
        _FrostColor ("冰霜亮色", Color) = (0.9, 0.97, 1, 1)
        _Brightness ("整体亮度", Range(0.5, 2)) = 1.1

        // ---- 镜面 ----
        _IceSpecColor ("镜面高光颜色", Color) = (1, 1, 1, 1)
        _SpecIntensity ("镜面强度", Range(0, 4)) = 1.5
        _SpecPower ("镜面收敛(越大越锐)", Range(1, 256)) = 60
        _FresnelColor ("边缘反光颜色", Color) = (0.85, 0.95, 1, 1)
        _FresnelPower ("边缘反光收敛", Range(0.5, 8)) = 3
        _FresnelIntensity ("边缘反光强度", Range(0, 2)) = 0.6
        _FloatOffset ("Float Offset (World Y)", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 150

        Pass
        {
            Name "BASE"
            Tags { "LightMode" = "ForwardBase" }
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 texcoord : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
            };

            sampler2D _MainTex; float4 _MainTex_ST;
            sampler2D _FrostTex; float4 _FrostTex_ST; float4 _FrostTex_TexelSize;
            float _TexAlpha;
            float _EffectMode;
            float _EffectStrength;
            float _EffectSpeed;
            float _EffectScale;
            fixed4 _PrimaryColor;
            fixed4 _SecondaryColor;
            float _FrostTiling;
            float4 _FrostOffset;
            float _BumpScale;
            fixed4 _IceColor;
            fixed4 _FrostColor;
            float _Brightness;
            fixed4 _IceSpecColor;
            float _SpecIntensity;
            float _SpecPower;
            fixed4 _FresnelColor;
            float _FresnelPower;
            float _FresnelIntensity;
            float _FloatOffset;

            v2f vert (appdata_t v)
            {
                v2f o;
                float4 worldPos = mul(unity_ObjectToWorld, v.vertex);
                worldPos.y += _FloatOffset;
                o.pos = mul(UNITY_MATRIX_VP, worldPos);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = worldPos.xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 英雄头像
                fixed4 portrait = tex2D(_MainTex, i.texcoord);

                float3 worldNormal = normalize(i.worldNormal);
                float3 worldLightDir = normalize(UnityWorldSpaceLightDir(i.worldPos));
                float3 viewDir = normalize(UnityWorldSpaceViewDir(i.worldPos));
                float lum = dot(portrait.rgb, float3(0.299, 0.587, 0.114));
                float fres = pow(1.0 - saturate(dot(worldNormal, viewDir)), 3.0);
                float t = _Time.y * _EffectSpeed;

                // ---- 8 失准(盲)：灰暗去色 + 灰雾 ----
                if (_EffectMode > 7.5)
                {
                    float3 gray = float3(lum, lum, lum);
                    float3 blindCol = lerp(gray, _PrimaryColor.rgb, 0.35) * 0.55;
                    blindCol += _SecondaryColor.rgb * fres * 0.35;
                    float3 col = lerp(portrait.rgb, blindCol, _EffectStrength);
                    return fixed4(col, portrait.a);
                }

                // ---- 7 连锁(锁)：暗金锁链菱格纹 ----
                if (_EffectMode > 6.5)
                {
                    float2 luv = i.texcoord * _EffectScale;
                    float diag1 = abs(frac((luv.x + luv.y) * 0.5) - 0.5);
                    float diag2 = abs(frac((luv.x - luv.y) * 0.5) - 0.5);
                    float link = smoothstep(0.40, 0.49, max(diag1, diag2));
                    float3 lockCol = lerp(_PrimaryColor.rgb, _SecondaryColor.rgb, link);
                    float3 col = lerp(portrait.rgb * 0.75, lockCol, _EffectStrength * 0.65);
                    col += _SecondaryColor.rgb * link * 0.35 + _SecondaryColor.rgb * fres * 0.65;
                    return fixed4(col, portrait.a);
                }

                // ---- 6 中毒(毒)：黄绿毒雾 + 上升气泡 ----
                if (_EffectMode > 5.5)
                {
                    float2 puv = i.texcoord * _EffectScale;
                    puv.y += t * 0.9;
                    float2 cell = floor(puv);
                    float2 cf = frac(puv) - 0.5;
                    float h = frac(sin(cell.x * 12.9898 + cell.y * 78.233) * 43758.5453);
                    float2 off = float2((h - 0.5) * 0.5, (frac(h * 7.13) - 0.5) * 0.5);
                    float d = length(cf + off);
                    float rad = 0.16 + 0.12 * h;
                    float bubble = smoothstep(rad, rad * 0.6, d) * step(0.35, h);
                    float mott = sin(i.texcoord.x * _EffectScale * 2.5 + t) * sin(i.texcoord.y * _EffectScale * 2.0 - t * 0.7);
                    mott = saturate(mott * 0.5 + 0.5);
                    float3 poison = lerp(_PrimaryColor.rgb, _SecondaryColor.rgb, saturate(mott * 0.55 + bubble));
                    float3 col = lerp(portrait.rgb, poison, _EffectStrength * 0.6);
                    col += _SecondaryColor.rgb * bubble * 0.8;
                    col += _PrimaryColor.rgb * fres * 0.5;
                    return fixed4(col, portrait.a);
                }

                // ---- 5 生命链接(链)：粉红灵链/脉络脉冲 ----
                if (_EffectMode > 4.5)
                {
                    float flow = sin((i.texcoord.x + i.texcoord.y * 0.5) * _EffectScale * 3.0 - t * 4.0
                        + sin(i.texcoord.y * _EffectScale * 2.0 + t * 2.0) * 2.0) * 0.5 + 0.5;
                    float pulse = 0.65 + 0.35 * sin(t * 5.0);
                    float veins = pow(flow, 3.0) * pulse;
                    float3 link = lerp(_PrimaryColor.rgb, _SecondaryColor.rgb, veins);
                    float3 col = lerp(portrait.rgb, link, _EffectStrength * 0.45 + veins * 0.35);
                    col += _SecondaryColor.rgb * veins * 0.7 + _PrimaryColor.rgb * fres * 0.6;
                    return fixed4(col, portrait.a);
                }

                // ---- 4 霸气(威震)：暗红压暗 + 金色脉动描边 ----
                if (_EffectMode > 3.5)
                {
                    float3 dark = portrait.rgb * 0.55 + _PrimaryColor.rgb * 0.25;
                    float pulse = 0.75 + 0.25 * sin(t * 2.5);
                    float rim = pow(1.0 - saturate(dot(worldNormal, viewDir)), 2.5);
                    float3 col = lerp(portrait.rgb, dark, _EffectStrength * 0.6);
                    col += _SecondaryColor.rgb * rim * pulse * 1.1;
                    col += _PrimaryColor.rgb * fres * 0.25;
                    return fixed4(col, portrait.a);
                }

                // ---- 3 石甲(据守)：灰白石化 + 金属高光 + 细裂纹 ----
                if (_EffectMode > 2.5)
                {
                    float grain = sin(i.texcoord.x * _EffectScale * 5.0 + sin(i.texcoord.y * _EffectScale * 3.0) * 2.0)
                        * sin(i.texcoord.y * _EffectScale * 4.0 + sin(i.texcoord.x * _EffectScale * 2.0) * 1.7);
                    grain = saturate(grain * 0.5 + 0.5);
                    float crack = pow(saturate(abs(sin(i.texcoord.x * _EffectScale * 3.0 + i.texcoord.y * _EffectScale * 4.0))), 24.0);
                    float3 stoneCol = lerp(_PrimaryColor.rgb, _SecondaryColor.rgb, saturate(grain * 0.45 + fres * 0.4));
                    float3 col = lerp(portrait.rgb, lum * stoneCol * 1.15, _EffectStrength);
                    col += _SecondaryColor.rgb * fres * 0.7;
                    col *= 1.0 - crack * 0.45;
                    return fixed4(col, portrait.a);
                }

                // ---- 2 雷电(雷衣)：蓝紫电弧 + 随机闪白 ----
                if (_EffectMode > 1.5)
                {
                    float s1 = sin((i.texcoord.x + i.texcoord.y * 0.6) * _EffectScale * 4.0 + t * 9.0
                        + sin(i.texcoord.y * _EffectScale * 2.0 + t * 5.0) * 3.0);
                    float s2 = sin((i.texcoord.x * 0.7 - i.texcoord.y) * _EffectScale * 5.0 - t * 11.0
                        + sin(i.texcoord.x * _EffectScale * 3.0 - t * 4.0) * 2.0);
                    float arcs = (pow(saturate(s1), 20.0) + pow(saturate(s2), 24.0)) * (0.65 + 0.35 * sin(t * 23.0));
                    float3 bolt = lerp(_PrimaryColor.rgb, _SecondaryColor.rgb, saturate(arcs));
                    float3 col = lerp(portrait.rgb, _PrimaryColor.rgb, _EffectStrength * 0.45);
                    col += bolt * arcs * 1.2 + _SecondaryColor.rgb * fres * 0.7;
                    return fixed4(col, portrait.a);
                }

                // ---- 1 火焰(焰衣)：橙红自发光 + 流动火纹 ----
                if (_EffectMode > 0.5)
                {
                    float flow = i.texcoord.y * _EffectScale + t * 2.0;
                    float wav = sin(i.texcoord.x * _EffectScale * 3.0 + sin(flow * 1.7) * 2.0 + t * 3.0) * 0.5 + 0.5;
                    float flame = pow(saturate(wav * (0.65 + 0.35 * sin(flow * 2.3 + t))), 1.6);
                    float3 hot = lerp(_PrimaryColor.rgb, _SecondaryColor.rgb, flame);
                    float3 col = lerp(portrait.rgb, hot, _EffectStrength * (0.35 + 0.45 * flame));
                    col += hot * flame * 0.8;
                    col += _SecondaryColor.rgb * fres * 0.8;
                    return fixed4(col, portrait.a);
                }

                // ---- 0 冰冻（原 FrozenIce 逻辑） ----
                // 冰晶高度场采样（中心 + 上下左右）
                float2 fuv = i.texcoord * _FrostTiling + _FrostOffset.xy;
                float2 texel = _FrostTex_TexelSize.xy * _FrostTiling;
                float hC = tex2D(_FrostTex, fuv).r;
                float hL = tex2D(_FrostTex, fuv - float2(texel.x, 0)).r;
                float hR = tex2D(_FrostTex, fuv + float2(texel.x, 0)).r;
                float hD = tex2D(_FrostTex, fuv - float2(0, texel.y)).r;
                float hU = tex2D(_FrostTex, fuv + float2(0, texel.y)).r;

                // 由高度梯度构造切空间法线（制造凹凸）
                float3 tn = normalize(float3((hL - hR) * _BumpScale, (hD - hU) * _BumpScale, 1.0));

                // 由屏幕导数构造切空间基（不依赖网格切线）
                float3 dpdx = ddx(i.worldPos);
                float3 dpdy = ddy(i.worldPos);
                float2 duvdx = ddx(i.texcoord);
                float2 duvdy = ddy(i.texcoord);
                float3 T = normalize(dpdx * duvdy.y - dpdy * duvdx.y);
                float3 B = normalize(cross(worldNormal, T));
                float3 N = normalize(T * tn.x + B * tn.y + worldNormal * tn.z);

                // 冰化头像：保留头像明暗结构、去色染冰蓝 + 冰晶亮斑
                fixed3 frozen = lum * _IceColor.rgb;
                frozen = lerp(frozen, _FrostColor.rgb, hC * 0.6);

                // 漫反射：用扰动法线，让冰面有明暗起伏
                float diff = max(0.0, dot(N, worldLightDir));
                frozen *= (0.7 + 0.3 * diff);

                // 镜面高光：用扰动法线 → 闪点/凹凸感
                float3 H = normalize(worldLightDir + viewDir);
                float spec = pow(saturate(dot(N, H)), _SpecPower) * _SpecIntensity;
                frozen += _IceSpecColor.rgb * spec;

                // 边缘反光（菲涅尔）→ 镜面感
                float fresIce = pow(1.0 - saturate(dot(N, viewDir)), _FresnelPower);
                frozen += _FresnelColor.rgb * fresIce * _FresnelIntensity;

                // 冰效与头像融合：_TexAlpha 控制冰化程度（0=纯头像 1=纯冰化）
                fixed3 col = lerp(portrait.rgb, frozen, _TexAlpha) * _Brightness;
                return fixed4(col, portrait.a);
            }
            ENDCG
        }
    }

    FallBack "Mobile/Diffuse"
}
