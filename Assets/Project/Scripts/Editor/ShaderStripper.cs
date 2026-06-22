#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

/// <summary>
/// Shader变体裁剪器
/// 核心策略：
///   1. TMP ShaderGraph → 精准关键词剔除（仅移除TMP文字绝对不需要的URP特性变体）
///   2. 其他非系统shader → 宽松上限（保留足够变体确保渲染正确）
///   3. 系统shader → 完全跳过
/// </summary>
public class ShaderStripper : IPreprocessShaders
{
    // 非系统shader的最大变体上限（足够覆盖正常URP特性组合）
    private const int MAX_VARIANTS_PER_SHADER = 300;

    // 完全跳过的shader（系统shader + URP内置shader，不要动）
    private static readonly HashSet<string> SKIP_SHADERS = new HashSet<string>
    {
        "Hidden/Universal Render Pipeline/Blit",
        "Hidden/Universal Render Pipeline/CopyDepth",
        "Hidden/Universal Render Pipeline/UberPost",
        "Hidden/Universal Render Pipeline/FinalPost",
        "Hidden/Universal Render Pipeline/ScreenSpaceShadows",
        "Hidden/Universal Render Pipeline/DepthNormals",
        "Universal Render Pipeline/Lit",
        "Universal Render Pipeline/Simple Lit",
        "Universal Render Pipeline/Unlit",
        "Universal Render Pipeline/Baked Lit",
        "Universal Render Pipeline/Particles/Lit",
        "Universal Render Pipeline/Particles/Simple Lit",
        "Universal Render Pipeline/Particles/Unlit",
        "Universal Render Pipeline/Nature/Terrain/Lit",
        "Universal Render Pipeline/2D/Sprite-Lit-Default",
        "Universal Render Pipeline/UI/Default",
        "Sprites/Default",
    };

    // TMP文字绝对不需要的URP特性关键词
    // 注意：只剔除TMP文字渲染用不到的，不剔除场景渲染可能用到的
    private static readonly HashSet<string> TMP_STRIP_KEYWORDS = new HashSet<string>
    {
        // Decal相关（TMP文字不需要贴花）
        "_DBUFFER_MRT1",
        "_DBUFFER_MRT2",
        "_DBUFFER_MRT3",
        // Detail Map（TMP文字不需要细节贴图）
        "_DETAIL_SCALED",
        // 调试显示（打包不需要）
        "_DEBUG_DISPLAY",
        // 光照层（TMP文字不受光照层影响，且小项目一般不用）
        "_LIGHT_LAYERS",
        // Native Render Pass（TMP文字渲染不依赖此特性）
        "_RENDER_PASS_ENABLED",
    };

    public int callbackOrder => 0;

    public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
    {
        string shaderName = shader.name;

        // 跳过系统shader
        if (SKIP_SHADERS.Contains(shaderName))
            return;

        int originalCount = data.Count;

        // TMP ShaderGraph shader → 精准关键词剔除
        if (IsTmpShader(shaderName))
        {
            StripTmpVariants(shaderName, snippet, data);
            return;
        }

        // 其他非系统shader → 限制最大变体数
        if (data.Count > MAX_VARIANTS_PER_SHADER)
        {
            while (data.Count > MAX_VARIANTS_PER_SHADER)
            {
                data.RemoveAt(data.Count - 1);
            }

            Debug.Log($"[ShaderStripper] {shaderName} (pass {snippet.passName}): " +
                      $"{originalCount} → {data.Count} variants (capped at {MAX_VARIANTS_PER_SHADER})");
        }
    }

    /// <summary>
    /// 判断是否为TMP相关shader
    /// </summary>
    private static bool IsTmpShader(string shaderName)
    {
        return shaderName.Contains("TextMeshPro") || shaderName.Contains("TMP_SDF");
    }

    /// <summary>
    /// 精准剔除TMP shader中不需要的URP特性关键词变体
    /// 只剔除TMP文字渲染绝对用不到的特性，不影响场景中其他物体的渲染
    /// </summary>
    private static void StripTmpVariants(string shaderName, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
    {
        int originalCount = data.Count;

        for (int i = data.Count - 1; i >= 0; i--)
        {
            ShaderCompilerData variant = data[i];
            ShaderKeywordSet keywords = variant.shaderKeywordSet;

            bool shouldStrip = false;
            foreach (string stripKeyword in TMP_STRIP_KEYWORDS)
            {
                ShaderKeyword kw = new ShaderKeyword(stripKeyword);
                if (keywords.IsEnabled(kw))
                {
                    shouldStrip = true;
                    break;
                }
            }

            if (shouldStrip)
            {
                data.RemoveAt(i);
            }
        }

        if (originalCount != data.Count)
        {
            Debug.Log($"[ShaderStripper] TMP shader '{shaderName}' (pass {snippet.passName}): " +
                      $"{originalCount} → {data.Count} variants (stripped {originalCount - data.Count} unused TMP variants)");
        }
    }
}
#endif
