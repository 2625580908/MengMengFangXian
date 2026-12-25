using System.Collections;
using UnityEngine;

internal static class TransformTween
{
    public static IEnumerator MoveLocal(Transform target, Vector3 destination, float duration)
    {
        Vector3 start = target.localPosition;

        if (duration <= 0f)
        {
            target.localPosition = destination;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            target.localPosition = Vector3.LerpUnclamped(start, destination, EaseOutQuad(progress));
            yield return null;
        }

        target.localPosition = destination;
    }

    public static IEnumerator RotateWorld(Transform target, Vector3 destinationEuler, float duration)
    {
        Quaternion start = target.rotation;
        Quaternion destination = Quaternion.Euler(destinationEuler);

        if (duration <= 0f)
        {
            target.rotation = destination;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            target.rotation = Quaternion.SlerpUnclamped(start, destination, EaseOutQuad(progress));
            yield return null;
        }

        target.rotation = destination;
    }

    private static float EaseOutQuad(float value)
    {
        return 1f - (1f - value) * (1f - value);
    }
}
