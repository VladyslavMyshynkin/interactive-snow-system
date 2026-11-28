using UnityEngine;

public class SnowPreThinMapGenerator : MonoBehaviour
{
    [Header("References")]
    public Terrain terrain;
    public Material snowMaterial;

    [Header("Map")]
    [Range(128, 2048)]
    public int resolution = 1024;

    [Header("Slope Threshold")]
    [Range(0f, 90f)]
    public float slopeTriggerAngle = 15f;

    [Header("Pre-Thinning Distance")]
    [Min(0.1f)]
    public float preThinDistance = 3f;

    [Header("Shader Property")]
    public string texturePropertyName = "_Snow_PreThin_Map";

    private Texture2D preThinTexture;

    void Start()
    {
        Generate();
    }

    [ContextMenu("Generate Pre-Thin Map")]
    public void Generate()
    {
        if (terrain == null)
        {
            Debug.LogError("SnowPreThinMapGenerator: Terrain is not assigned.");
            return;
        }

        if (snowMaterial == null)
        {
            Debug.LogError("SnowPreThinMapGenerator: Snow material is not assigned.");
            return;
        }

        resolution = Mathf.Max(32, resolution);

        TerrainData terrainData = terrain.terrainData;

        float terrainWidth = terrainData.size.x;
        float terrainLength = terrainData.size.z;

        float stepX = terrainWidth / (resolution - 1f);

        float stepZ = terrainLength / (resolution - 1f);

        float diagonalStep = Mathf.Sqrt(stepX * stepX + stepZ * stepZ);

        int count = resolution * resolution;

        float[] distances = new float[count];

        const float INF = 1000000f;

        // Mark steep terrain samples as distance zero.
        for (int y = 0; y < resolution; y++)
        {
            float v = (float)y / (resolution - 1);

            for (int x = 0; x < resolution; x++)
            {
                float u = (float)x / (resolution - 1);

                float steepness = terrainData.GetSteepness(u, v);

                int index = y * resolution + x;

                if (steepness >= slopeTriggerAngle)
                {
                    distances[index] = 0f;
                }
                else
                {
                    distances[index] = INF;
                }
            }
        }

        // First distance-transform pass, using previously visited neighbors.
        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                int index = y * resolution + x;

                float best = distances[index];

                if (x > 0)
                {
                    best = Mathf.Min(best, distances[index - 1] + stepX);
                }

                if (y > 0)
                {
                    best = Mathf.Min(best, distances[index - resolution] + stepZ);
                }

                if (x > 0 && y > 0)
                {
                    best = Mathf.Min(best, distances[index - resolution - 1] + diagonalStep);
                }

                if (x < resolution - 1 && y > 0)
                {
                    best = Mathf.Min(best, distances[index - resolution + 1] + diagonalStep);
                }

                distances[index] = best;
            }
        }

        // Second distance-transform pass, using the opposite neighbors.
        for (int y = resolution - 1;
             y >= 0;
             y--)
        {
            for (int x = resolution - 1;
                 x >= 0;
                 x--)
            {
                int index = y * resolution + x;

                float best = distances[index];

                if (x < resolution - 1)
                {
                    best = Mathf.Min(best, distances[index + 1] + stepX);
                }

                if (y < resolution - 1)
                {
                    best = Mathf.Min(best, distances[index + resolution] + stepZ);
                }

                if (x < resolution - 1 && y < resolution - 1)
                {
                    best = Mathf.Min(best, distances[index + resolution + 1] + diagonalStep);
                }

                if (x > 0 && y < resolution - 1)
                {
                    best = Mathf.Min(best, distances[index + resolution - 1] + diagonalStep);
                }

                distances[index] = best;
            }
        }

        // Map distance to a smooth mask: black near slopes, white farther away.
        Color32[] pixels = new Color32[count];

        float safeDistance = Mathf.Max(0.01f, preThinDistance);

        for (int i = 0; i < count; i++)
        {
            float value = Mathf.Clamp01(distances[i] / safeDistance);

            value = value * value * (3f - 2f * value);

            byte byteValue = (byte)Mathf.RoundToInt(value * 255f);

            pixels[i] = new Color32(byteValue, byteValue, byteValue, 255);
        }

        if (preThinTexture != null)
        {
            if (Application.isPlaying)
            {
                Destroy(preThinTexture);
            }
            else
            {
                DestroyImmediate(preThinTexture);
            }
        }

        preThinTexture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, true);

        preThinTexture.name = "Snow Pre-Thin Map";

        preThinTexture.wrapMode = TextureWrapMode.Clamp;

        preThinTexture.filterMode = FilterMode.Bilinear;

        preThinTexture.SetPixels32(pixels);

        preThinTexture.Apply(false, false);

        snowMaterial.SetTexture(texturePropertyName, preThinTexture);

        Debug.Log("SnowPreThinMapGenerator: Map generated. " + "Slope angle = " + slopeTriggerAngle +
            ", Pre-thin distance = " + preThinDistance + " m.");
    }

    void OnDestroy()
    {
        if (preThinTexture == null)
            return;

        if (Application.isPlaying)
        {
            Destroy(preThinTexture);
        }
        else
        {
            DestroyImmediate(preThinTexture);
        }
    }
}
