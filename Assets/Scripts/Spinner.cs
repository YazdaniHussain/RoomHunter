using UnityEngine;

/// <summary>Spins and bobs an object (used for the key pickup).</summary>
public class Spinner : MonoBehaviour
{
    public float degreesPerSecond = 90f;
    public float bobHeight = 0.15f;
    public float bobSpeed = 2f;

    private Vector3 startPosition;

    private void Start()
    {
        startPosition = transform.localPosition;
    }

    private void Update()
    {
        transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.World);
        transform.localPosition = startPosition + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobHeight;
    }
}
