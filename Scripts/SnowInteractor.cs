using UnityEngine;

public class SnowInteractor : MonoBehaviour
{
    [Header("References")]
    public Material snowMaterial;
    public Transform player;

    [Header("Interaction Offset")]
    public float forwardOffset = 1.0f;

    [Header("Shader Properties")]
    public string positionPropertyName = "_Player_Position";
    public string forwardPropertyName = "_Player_Forward";

    void Update()
    {
        if (snowMaterial == null || player == null)
            return;

        // Offset the interaction point in front of the player.
        Vector3 snowPushPosition = player.position + player.forward * forwardOffset;

        // Pass the interaction point and direction to the shader.
        snowMaterial.SetVector(positionPropertyName, snowPushPosition);

        snowMaterial.SetVector(forwardPropertyName, player.forward);
    }
}
