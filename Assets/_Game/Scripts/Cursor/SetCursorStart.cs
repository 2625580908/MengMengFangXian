using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SetCursorStart : MonoBehaviour
{
    public Texture2D cursor;

    void Start()
    {
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
    }

}
