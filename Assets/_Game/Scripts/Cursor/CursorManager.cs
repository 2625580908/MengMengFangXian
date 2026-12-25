using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CursorManager : MonoBehaviour
{
    public static CursorManager Instance;
    public Texture2D cursor1, cursor2;
    public bool isCursor2;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        // The old oversized hoof cursor was useful for desktop input, but is not
        // meaningful in a headset. Keep a normal OS cursor in the Editor and hide
        // it on device; the XRI hand line is now the pointer feedback.
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
#if UNITY_ANDROID && !UNITY_EDITOR
        Cursor.visible = false;
#else
        Cursor.visible = true;
#endif
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
