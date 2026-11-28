using UnityEngine;

[DefaultExecutionOrder(-100)]
public class SnowCoverageMapGenerator : MonoBehaviour
{
    [Header("References")]
    public Terrain terrain;
    public Material snowMaterial;

    [Header("Map Resolution")]
    [Range(128, 2048)]
    public int resolution = 1024;

    [Header("Slope Coverage")]
    [Range(0f, 70f)]
    public float fullSnowAngle = 15f;

    [Range(1f, 89f)]
    public float noSnowAngle = 75f;

    [Header("Macro Slope")]
    [Tooltip("Distance used to sample the broader terrain slope.")]
    public float macroSampleDistance = 3f;

    [Range(0f, 1f)]
    public float macroInfluence = 0.35f;

    [Header("Edge Noise")]

    [Tooltip("World-space size of large coverage patches.")]
    public float noiseWorldScale = 12f;

    [Tooltip("Influence of large-scale noise on the coverage angle.")]
    public float noiseAngleStrength = 2f;

    [Tooltip("World-space size of fine coverage edge details.")]
    public float detailNoiseWorldScale = 3f;

    [Tooltip("Influence of fine-scale noise on the coverage angle.")]
    public float detailNoiseAngleStrength = 1.2f;

    [Header("Shader Properties")]
    public string coverageTextureProperty = "_Snow_Coverage_Map";
    public string terrainOriginProperty = "_Terrain_Origin";
    public string terrainSizeProperty = "_Terrain_Size";

    private Texture2D coverageTexture;

    public Texture2D CoverageTexture => coverageTexture;

    void Awake()
    {
        GenerateAndApply();
    }

    [ContextMenu("Generate And Apply Coverage Map")]
    public void GenerateAndApply()
    {
        if (terrain == null)
        {
            Debug.LogError("SnowCoverageMapGenerator: Terrain is not assigned.");

            return;
        }

        if (snowMaterial == null)
        {
            Debug.LogError("SnowCoverageMapGenerator: Snow material is not assigned.");

            return;
        }

        TerrainData terrainData = terrain.terrainData;

        Vector3 terrainSize = terrainData.size;

        Vector3 terrainOrigin = terrain.transform.position;

        resolution = Mathf.Clamp(resolution, 128, 2048);

        if (coverageTexture != null)
        {
            if (Application.isPlaying)
            {
                Destroy(coverageTexture);
            }
            else
            {
                DestroyImmediate(coverageTexture);
            }
        }

        coverageTexture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, true);

        coverageTexture.name = "Runtime_SnowCoverageMap";

        coverageTexture.wrapMode = TextureWrapMode.Clamp;

        coverageTexture.filterMode = FilterMode.Bilinear;

        coverageTexture.anisoLevel = 0;

        Color[] pixels = new Color[resolution * resolution];

        int index = 0;

        for (int y = 0; y < resolution; y++)
        {
            float v = (float)y / (resolution - 1);

            for (int x = 0; x < resolution; x++)
            {
                float u = (float)x / (resolution - 1);

                // Combine local steepness with the surrounding terrain slope.
                float localSlope = terrainData.GetSteepness(u, v);

                float macroSlope = CalculateMacroSlope(terrainData, u, v, terrainSize);

                float slope = Mathf.Lerp(localSlope, Mathf.Max(localSlope, macroSlope), macroInfluence);

                float worldX = terrainOrigin.x + u * terrainSize.x;

                float worldZ = terrainOrigin.z + v * terrainSize.z;

                float safeNoiseScale = Mathf.Max(0.01f, noiseWorldScale);

                // Use world-space noise so the pattern follows the terrain.
                float largeNoise = Mathf.PerlinNoise(worldX / safeNoiseScale, worldZ / safeNoiseScale);

                largeNoise = largeNoise * 2f - 1f;

                float safeDetailScale = Mathf.Max(0.01f, detailNoiseWorldScale);

                float detailNoise = Mathf.PerlinNoise(worldX / safeDetailScale + 31.7f,
                        worldZ / safeDetailScale + 73.1f);

                detailNoise = detailNoise * 2f - 1f;

                slope += largeNoise * noiseAngleStrength;

                slope += detailNoise * detailNoiseAngleStrength;

                // Convert the adjusted slope into a coverage value between 0 and 1.
                float coverage = CalculateCoverage(slope);

                pixels[index] = new Color(coverage, coverage, coverage, 1f);

                index++;
            }
        }

        // Store the coverage values in a texture for the shader.
        coverageTexture.SetPixels(pixels);

        coverageTexture.Apply(false, false);

        if (snowMaterial.HasProperty(coverageTextureProperty))
        {
            snowMaterial.SetTexture(coverageTextureProperty, coverageTexture);
        }

        if (snowMaterial.HasProperty(terrainOriginProperty))
        {
            snowMaterial.SetVector(terrainOriginProperty, new Vector4(terrainOrigin.x, terrainOrigin.y,
                    terrainOrigin.z, 0f));
        }

        if (snowMaterial.HasProperty(terrainSizeProperty))
        {
            snowMaterial.SetVector(terrainSizeProperty, new Vector4(terrainSize.x, terrainSize.y, terrainSize.z,
                    0f));
        }

        Debug.Log("SnowCoverageMapGenerator: Coverage map generated: " + resolution + " x " + resolution);
    }

    float CalculateCoverage(float slope)
    {
        float start = Mathf.Min(fullSnowAngle, noSnowAngle - 0.01f);

        float end = Mathf.Max(noSnowAngle, start + 0.01f);

        if (slope <= start)
            return 1f;

        if (slope >= end)
            return 0f;

        // Smooth the transition between full coverage and bare ground.
        float t = Mathf.InverseLerp(start, end, slope);

        t = t * t * (3f - 2f * t);

        return 1f - t;
    }

    // Estimate the broader slope from height samples along X and Z.
    float CalculateMacroSlope(TerrainData terrainData, float u, float v, Vector3 terrainSize)
    {
        float distance = Mathf.Max(0.01f, macroSampleDistance);

        float du = distance / Mathf.Max(terrainSize.x, 0.01f);

        float dv = distance / Mathf.Max(terrainSize.z, 0.01f);

        float leftU = Mathf.Clamp01(u - du);

        float rightU = Mathf.Clamp01(u + du);

        float backV = Mathf.Clamp01(v - dv);

        float forwardV = Mathf.Clamp01(v + dv);

        float leftHeight = terrainData.GetInterpolatedHeight(leftU, v);

        float rightHeight = terrainData.GetInterpolatedHeight(rightU, v);

        float backHeight = terrainData.GetInterpolatedHeight(u, backV);

        float forwardHeight = terrainData.GetInterpolatedHeight(u, forwardV);

        float worldDistanceX = Mathf.Max((rightU - leftU) * terrainSize.x, 0.001f);

        float worldDistanceZ = Mathf.Max((forwardV - backV) * terrainSize.z, 0.001f);

        float slopeX = (rightHeight - leftHeight) / worldDistanceX;

        float slopeZ = (forwardHeight - backHeight) / worldDistanceZ;

        float gradient = Mathf.Sqrt(slopeX * slopeX + slopeZ * slopeZ);

        return
            Mathf.Atan(gradient) * Mathf.Rad2Deg;
    }

    void OnDestroy()
    {
        if (coverageTexture == null)
            return;

        if (Application.isPlaying)
        {
            Destroy(coverageTexture);
        }
    }
}
