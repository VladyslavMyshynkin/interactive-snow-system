using System;
using System.Collections.Generic;
using UnityEngine;

public class PersistentSnowTrail : MonoBehaviour
{
    [Header("References")]
    public Transform player;
    public Material snowMaterial;

    [Header("Chunk Deformation Map")]
    public int chunkTextureResolution = 256;
    public string texturePropertyName = "_Deformation_Map";

    [Header("Texture Updates")]
    [Tooltip("0.05 seconds allows up to 20 texture update cycles per second.")]
    public float textureUploadInterval = 0.05f;

    [Header("Ground Check")]
    public float groundCheckDistance = 0.7f;

    [Header("Trail Dimensions")]
    public float forwardOffset = 0.6f;
    public float trailHalfWidth = 0.70f;
    public float trailHalfLength = 1.40f;

    [Header("Trail Variation")]
    [Range(0f, 0.5f)]
    public float widthVariation = 0.30f;

    public float sideVariation = 0.10f;

    [Range(0f, 0.5f)]
    public float depthVariation = 0.22f;

    [Range(0f, 0.4f)]
    public float edgeIrregularity = 0.12f;

    public float irregularityScale = 1.8f;

    [Header("Trail Shape")]
    [Range(0f, 1f)]
    public float stampStrength = 1f;

    [Range(0.01f, 0.9f)]
    public float edgeSoftness = 0.25f;

    [Header("Stamp Spacing")]
    public float minDistanceBetweenStamps = 0.08f;

    // Store the deformation texture and modified bounds for one chunk.
    private class ChunkData
    {
        public MeshFilter meshFilter;
        public MeshRenderer meshRenderer;

        public Texture2D deformationTexture;
        public Color32[] pixels;

        public bool isDirty = false;

        public int dirtyMinX;
        public int dirtyMinY;
        public int dirtyMaxX;
        public int dirtyMaxY;
    }

    private readonly Dictionary<Vector2Int, ChunkData> activeChunks = new Dictionary<Vector2Int, ChunkData>();

    // Only chunks with pending changes need a texture update.
    private readonly List<ChunkData> dirtyChunks = new List<ChunkData>();

    private SnowMeshGenerator generator;

    private CharacterController characterController;

    private TerrainCollider targetTerrainCollider;

    private Texture2D blackTexture;

    private MaterialPropertyBlock propertyBlock;

    private int deformationTextureID;

    private Vector3 lastStampPosition;

    private bool hasLastStamp = false;

    private float travelledDistance = 0f;

    private bool initialized = false;

    private float uploadTimer = 0f;

    void Start()
    {
        generator = GetComponent<SnowMeshGenerator>();

        if (generator == null)
        {
            Debug.LogError("PersistentSnowTrail: SnowMeshGenerator is missing.");

            enabled = false;
            return;
        }

        if (player != null)
        {
            characterController = player.GetComponent<CharacterController>();
        }

        deformationTextureID = Shader.PropertyToID(texturePropertyName);

        propertyBlock = new MaterialPropertyBlock();

        CreateBlackTexture();
    }

    void Update()
    {
        if (!initialized)
        {
            TryInitialize();

            if (!initialized)
                return;
        }

        uploadTimer += Time.deltaTime;

        if (textureUploadInterval <= 0f || uploadTimer >= textureUploadInterval)
        {
            uploadTimer = 0f;

            FlushDirtyTextures();
        }

        if (player == null)
            return;

        if (!CanMakeSnowTrail())
        {
            hasLastStamp = false;

            return;
        }

        Vector3 stampPosition = player.position + player.forward * forwardOffset;

        Vector3 flatPosition = new Vector3(stampPosition.x, 0f, stampPosition.z);

        if (!hasLastStamp)
        {
            StampSnow(stampPosition, player.forward);

            lastStampPosition = flatPosition;

            hasLastStamp = true;

            return;
        }

        float moved = Vector3.Distance(flatPosition, lastStampPosition);

        if (moved <
            minDistanceBetweenStamps)
        {
            return;
        }

        travelledDistance += moved;

        StampSnow(stampPosition, player.forward);

        lastStampPosition = flatPosition;
    }

    void TryInitialize()
    {
        if (generator == null)
            return;

        if (!generator.IsReady)
            return;

        if (generator.terrain == null)
            return;

        targetTerrainCollider = generator.terrain.GetComponent<TerrainCollider>();

        if (targetTerrainCollider == null)
        {
            Debug.LogError("PersistentSnowTrail: TerrainCollider is missing.");

            enabled = false;
            return;
        }

        if (snowMaterial != null)
        {
            snowMaterial.SetTexture(texturePropertyName, blackTexture);
        }

        initialized = true;

        Debug.Log("PersistentSnowTrail: Initialized.");
    }

    // Allow stamps only when the player is standing on the target terrain.
    bool CanMakeSnowTrail()
    {
        if (characterController != null)
        {
            if (!characterController.isGrounded)
                return false;
        }

        Vector3 origin;

        if (characterController != null)
        {
            Bounds bounds = characterController.bounds;

            origin = new Vector3(bounds.center.x, bounds.min.y + 0.25f, bounds.center.z);
        }
        else
        {
            origin = player.position + Vector3.up * 0.35f;
        }

        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, groundCheckDistance, ~0,
                QueryTriggerInteraction.Ignore);

        if (hits == null || hits.Length == 0)
        {
            return false;
        }

        // Check the nearest non-player collider first.
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            Transform hitTransform = hit.collider.transform;

            if (hitTransform == player || hitTransform.IsChildOf(player))
            {
                continue;
            }

            return
                hit.collider == targetTerrainCollider;
        }

        return false;
    }

    void CreateBlackTexture()
    {
        blackTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);

        blackTexture.name = "Empty Snow Deformation";

        blackTexture.wrapMode = TextureWrapMode.Clamp;

        blackTexture.filterMode = FilterMode.Bilinear;

        Color32 black = new Color32(0, 0, 0, 255);

        blackTexture.SetPixels32(new Color32[]
            {
                black, black, black, black
            }
        );

        blackTexture.Apply(false, false);
    }

    // Allocate a deformation texture only when a chunk is visited by a stamp.
    ChunkData GetOrCreateChunk(int chunkX, int chunkZ)
    {
        Vector2Int key = new Vector2Int(chunkX, chunkZ);

        ChunkData existing;

        if (activeChunks.TryGetValue(key, out existing))
        {
            return existing;
        }

        MeshFilter meshFilter;
        MeshRenderer meshRenderer;

        if (!generator.TryGetChunk(chunkX, chunkZ, out meshFilter, out meshRenderer))
        {
            return null;
        }

        ChunkData chunk = new ChunkData();

        chunk.meshFilter = meshFilter;

        chunk.meshRenderer = meshRenderer;

        CreateChunkTexture(chunk, chunkX, chunkZ);

        activeChunks.Add(key, chunk);

        return chunk;
    }

    void CreateChunkTexture(ChunkData chunk, int chunkX, int chunkZ)
    {
        int resolution = Mathf.Max(32, chunkTextureResolution);

        chunk.deformationTexture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, true);

        chunk.deformationTexture.name = "Snow Deformation " + chunkX + "_" + chunkZ;

        chunk.deformationTexture.wrapMode = TextureWrapMode.Clamp;

        chunk.deformationTexture.filterMode = FilterMode.Bilinear;

        chunk.pixels = new Color32[resolution * resolution];

        Color32 black = new Color32(0, 0, 0, 255);

        for (int i = 0;
             i < chunk.pixels.Length;
             i++)
        {
            chunk.pixels[i] = black;
        }

        chunk.deformationTexture.SetPixels32(chunk.pixels);

        chunk.deformationTexture.Apply(false, false);

        ApplyTexture(chunk, chunk.deformationTexture);
    }

    // Assign a separate texture to each renderer without cloning the material.
    void ApplyTexture(ChunkData chunk, Texture texture)
    {
        if (chunk.meshRenderer == null)
            return;

        chunk.meshRenderer.GetPropertyBlock(propertyBlock);

        propertyBlock.SetTexture(deformationTextureID, texture);

        chunk.meshRenderer.SetPropertyBlock(propertyBlock);
    }

    // Expand the rectangle that contains modified pixels.
    void MarkDirty(ChunkData chunk, int x, int y)
    {
        if (!chunk.isDirty)
        {
            chunk.isDirty = true;

            chunk.dirtyMinX = x;
            chunk.dirtyMaxX = x;

            chunk.dirtyMinY = y;
            chunk.dirtyMaxY = y;

            dirtyChunks.Add(chunk);

            return;
        }

        if (x < chunk.dirtyMinX)
            chunk.dirtyMinX = x;

        if (x > chunk.dirtyMaxX)
            chunk.dirtyMaxX = x;

        if (y < chunk.dirtyMinY)
            chunk.dirtyMinY = y;

        if (y > chunk.dirtyMaxY)
            chunk.dirtyMaxY = y;
    }

    // Copy changed pixel rectangles into their textures and apply the updates.
    void FlushDirtyTextures()
    {
        if (dirtyChunks.Count == 0)
            return;

        for (int c = 0;
             c < dirtyChunks.Count;
             c++)
        {
            ChunkData chunk = dirtyChunks[c];

            if (chunk == null || !chunk.isDirty || chunk.deformationTexture == null || chunk.pixels == null)
            {
                continue;
            }

            int width = chunk.dirtyMaxX - chunk.dirtyMinX + 1;

            int height = chunk.dirtyMaxY - chunk.dirtyMinY + 1;

            if (width <= 0 || height <= 0)
            {
                chunk.isDirty = false;
                continue;
            }

            Color32[] dirtyPixels = new Color32[width * height];

            int resolution = chunk.deformationTexture.width;

            for (int row = 0;
                 row < height;
                 row++)
            {
                int sourceIndex = (chunk.dirtyMinY + row) * resolution + chunk.dirtyMinX;

                int destinationIndex = row * width;

                Array.Copy(chunk.pixels, sourceIndex, dirtyPixels, destinationIndex, width);
            }

            chunk.deformationTexture.SetPixels32(chunk.dirtyMinX, chunk.dirtyMinY, width, height, dirtyPixels);

            chunk.deformationTexture.Apply(false, false);

            chunk.isDirty = false;
        }

        dirtyChunks.Clear();
    }

    void StampSnow(Vector3 worldPosition, Vector3 worldForward)
    {
        worldForward.y = 0f;

        if (worldForward.sqrMagnitude <
            0.001f)
        {
            return;
        }

        worldForward.Normalize();

        Vector3 worldRight = new Vector3(worldForward.z, 0f, -worldForward.x);

        // Vary the stamp width smoothly along the traveled path.
        float widthNoise = Mathf.PerlinNoise(travelledDistance * 0.65f, 12.37f);

        float widthMultiplier = Mathf.Lerp(1f - widthVariation, 1f + widthVariation, widthNoise);

        float localHalfWidth = trailHalfWidth * widthMultiplier;

        // Shift the stamp sideways to avoid a perfectly straight trail.
        float sideNoise = Mathf.PerlinNoise(travelledDistance * 0.45f, 47.13f) * 2f - 1f;

        Vector3 centerWorld = worldPosition + worldRight * sideNoise * sideVariation;

        // Vary the deformation strength along the trail.
        float depthNoise = Mathf.PerlinNoise(travelledDistance * 0.55f, 83.91f);

        float localStrength = stampStrength * Mathf.Lerp(1f - depthVariation, 1f, depthNoise);

        float maxRadius = Mathf.Max(localHalfWidth, trailHalfLength) + sideVariation + 0.1f;

        int centerChunkX;
        int centerChunkZ;

        if (!generator.WorldToChunkIndex(centerWorld, out centerChunkX, out centerChunkZ))
        {
            return;
        }

        int chunkRange = Mathf.CeilToInt(maxRadius / generator.chunkSize) + 1;

        for (int z = centerChunkZ - chunkRange;
             z <= centerChunkZ + chunkRange;
             z++)
        {
            for (int x = centerChunkX - chunkRange;
                 x <= centerChunkX + chunkRange;
                 x++)
            {
                MeshFilter meshFilter;
                MeshRenderer meshRenderer;

                if (!generator.TryGetChunk(x, z, out meshFilter, out meshRenderer))
                {
                    continue;
                }

                if (meshFilter == null || meshRenderer == null || meshFilter.sharedMesh == null)
                {
                    continue;
                }

                Bounds worldBounds = meshRenderer.bounds;

                if (centerWorld.x + maxRadius <
                        worldBounds.min.x || centerWorld.x - maxRadius >
                        worldBounds.max.x || centerWorld.z + maxRadius <
                        worldBounds.min.z || centerWorld.z - maxRadius >
                        worldBounds.max.z)
                {
                    continue;
                }

                ChunkData chunk = GetOrCreateChunk(x, z);

                if (chunk == null)
                    continue;

                StampIntoChunk(chunk, centerWorld, worldForward, localHalfWidth, localStrength, maxRadius);
            }
        }
    }

    // Convert the stamp into chunk texture coordinates and update affected pixels.
    void StampIntoChunk(ChunkData chunk, Vector3 centerWorld, Vector3 worldForward, float localHalfWidth,
        float localStrength, float maxRadius)
    {
        Mesh mesh = chunk.meshFilter.sharedMesh;

        if (mesh == null || chunk.deformationTexture == null || chunk.pixels == null)
        {
            return;
        }

        int resolution = chunk.deformationTexture.width;

        Bounds bounds = mesh.bounds;

        Transform chunkTransform = chunk.meshRenderer.transform;

        Vector3 centerLocal = chunkTransform.InverseTransformPoint(centerWorld);

        Vector3 localForward = chunkTransform.InverseTransformDirection(worldForward);

        localForward.y = 0f;

        if (localForward.sqrMagnitude <
            0.001f)
        {
            return;
        }

        localForward.Normalize();

        Vector3 localRight = new Vector3(localForward.z, 0f, -localForward.x);

        float sizeX = Mathf.Max(0.0001f, bounds.size.x);

        float sizeZ = Mathf.Max(0.0001f, bounds.size.z);

        float centerU = (centerLocal.x - bounds.min.x) / sizeX;

        float centerV = (centerLocal.z - bounds.min.z) / sizeZ;

        int centerX = Mathf.RoundToInt(centerU * (resolution - 1));

        int centerY = Mathf.RoundToInt(centerV * (resolution - 1));

        int radiusX = Mathf.CeilToInt(maxRadius / sizeX * resolution) + 2;

        int radiusY = Mathf.CeilToInt(maxRadius / sizeZ * resolution) + 2;

        int minX = Mathf.Max(0, centerX - radiusX);

        int maxX = Mathf.Min(resolution - 1, centerX + radiusX);

        int minY = Mathf.Max(0, centerY - radiusY);

        int maxY = Mathf.Min(resolution - 1, centerY + radiusY);

        for (int y = minY;
             y <= maxY;
             y++)
        {
            float v = (float)y / (resolution - 1);

            float localZ = Mathf.Lerp(bounds.min.z, bounds.max.z, v);

            for (int x = minX;
                 x <= maxX;
                 x++)
            {
                float u = (float)x / (resolution - 1);

                float localX = Mathf.Lerp(bounds.min.x, bounds.max.x, u);

                Vector3 delta = new Vector3(localX - centerLocal.x,

                        0f,

                        localZ - centerLocal.z);

                float side = Vector3.Dot(delta, localRight) / localHalfWidth;

                float forwardDistance = Vector3.Dot(delta, localForward) / trailHalfLength;

                float distance = Mathf.Sqrt(side * side + forwardDistance * forwardDistance);

                Vector3 worldPoint = chunkTransform.TransformPoint(new Vector3(localX, 0f, localZ));

                // Distort the stamp boundary with world-space noise.
                float edgeNoise = Mathf.PerlinNoise(worldPoint.x * irregularityScale + 20f,

                        worldPoint.z * irregularityScale + 60f);

                float irregular = (edgeNoise * 2f - 1f) * edgeIrregularity;

                float distortedDistance = distance + irregular;

                if (distortedDistance > 1f)
                    continue;

                float normalizedDistance = Mathf.Clamp01(distortedDistance);

                float value = 1f - Mathf.SmoothStep(0f, 1f, normalizedDistance);

                value = Mathf.Pow(value, 0.7f);

                float surfaceNoise = Mathf.PerlinNoise(worldPoint.x * 2.3f + 71f,

                        worldPoint.z * 2.3f + 31f);

                float surfaceMultiplier = Mathf.Lerp(0.88f, 1f, surfaceNoise);

                value *= localStrength * surfaceMultiplier;

                int index = y * resolution + x;

                float oldValue = chunk.pixels[index].r / 255f;

                // Preserve existing deformation when stamps overlap.
                float newValue = Mathf.Max(oldValue, value);

                if (newValue <= oldValue)
                    continue;

                byte byteValue = (byte)Mathf.RoundToInt(Mathf.Clamp01(newValue) * 255f);

                chunk.pixels[index] = new Color32(byteValue, byteValue, byteValue, 255);

                MarkDirty(chunk, x, y);
            }
        }
    }

    // Apply pending texture changes before disabling the component.
    void OnDisable()
    {
        FlushDirtyTextures();
    }

    void OnDestroy()
    {
        FlushDirtyTextures();

        if (blackTexture != null)
        {
            Destroy(blackTexture);
        }

        foreach (KeyValuePair<Vector2Int, ChunkData>
            pair in activeChunks)
        {
            if (pair.Value.deformationTexture != null)
            {
                Destroy(pair.Value.deformationTexture);
            }
        }
    }
}
