using UnityEngine;

[DefaultExecutionOrder(300)]
public sealed class TabletopTowerArtFollower : MonoBehaviour
{
    public TabletopTarget target;
    public Transform sourceVisual;
    public Transform sourceMotion;

    Transform level;
    Quaternion sourceRotationAtRest, visualRotationAtRest;
    Vector3 sourcePositionAtRest, visualPositionAtRest;
    Vector3 sourceScaleAtRest, visualScaleAtRest;

    void Start()
    {
        level = GetComponentInParent<TabletopLevel>().transform;
        sourceRotationAtRest = Quaternion.Inverse(level.rotation) * sourceVisual.rotation;
        visualRotationAtRest = Quaternion.Inverse(level.rotation) * transform.rotation;
        sourcePositionAtRest = level.InverseTransformPoint(sourceMotion.position);
        visualPositionAtRest = level.InverseTransformPoint(transform.position);
        sourceScaleAtRest = RelativeScale(sourceVisual.lossyScale, level.lossyScale);
        visualScaleAtRest = transform.localScale;
    }

    void LateUpdate()
    {
        if (level == null || sourceVisual == null || sourceMotion == null) return;
        var rotation = Quaternion.Inverse(level.rotation) * sourceVisual.rotation;
        transform.rotation = level.rotation * (rotation * Quaternion.Inverse(sourceRotationAtRest)) * visualRotationAtRest;
        transform.position = level.TransformPoint(visualPositionAtRest + level.InverseTransformPoint(sourceMotion.position) - sourcePositionAtRest);
        var relativeScale = RelativeScale(sourceVisual.lossyScale, level.lossyScale);
        transform.localScale = Vector3.Scale(visualScaleAtRest, RelativeScale(relativeScale, sourceScaleAtRest));
    }

    static Vector3 RelativeScale(Vector3 value, Vector3 basis) => new Vector3(
        value.x / basis.x, value.y / basis.y, value.z / basis.z);
}
