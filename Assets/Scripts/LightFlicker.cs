using UnityEngine;

/// <summary>Makes a light flicker like an old bulb (horror mood).</summary>
[RequireComponent(typeof(Light))]
public class LightFlicker : MonoBehaviour
{
    [Range(0f, 1f)] public float amount = 0.35f;
    public float speed = 3f;

    private Light targetLight;
    private float baseIntensity;
    private float seed;

    private void Start()
    {
        targetLight = GetComponent<Light>();
        baseIntensity = targetLight.intensity;
        seed = Random.value * 100f;
    }

    private void Update()
    {
        // Smooth random wobble
        float n = Mathf.PerlinNoise(seed, Time.time * speed);
        float intensity = baseIntensity * (1f - amount + n * amount * 1.4f);

        // Occasionally the bulb almost dies
        if (Mathf.PerlinNoise(seed + 50f, Time.time * 0.7f) > 0.8f) intensity *= 0.25f;

        targetLight.intensity = intensity;
    }
}
