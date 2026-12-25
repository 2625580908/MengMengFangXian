using UnityEngine;

[ExecuteAlways]
public sealed class TabletopTowerPlacementLink : MonoBehaviour
{
    public Transform tower;
    public Transform art;
    public Vector3 stationLocalPosition;
    public Vector3 artLocalPosition;

#if UNITY_EDITOR
    void Update()
    {
        if (Application.isPlaying || tower == null || art == null || transform.parent != tower) return;

        if ((transform.localPosition - stationLocalPosition).sqrMagnitude > 1e-10f)
        {
            var delta = transform.position - tower.TransformPoint(stationLocalPosition);
            tower.position += delta;
            transform.localPosition = stationLocalPosition;
            UnityEditor.EditorUtility.SetDirty(tower);
            UnityEditor.EditorUtility.SetDirty(transform);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
        else if ((art.localPosition - artLocalPosition).sqrMagnitude > 1e-10f)
        {
            var delta = art.position - transform.TransformPoint(artLocalPosition);
            tower.position += delta;
            art.localPosition = artLocalPosition;
            UnityEditor.EditorUtility.SetDirty(tower);
            UnityEditor.EditorUtility.SetDirty(art);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
    }
#endif
}
