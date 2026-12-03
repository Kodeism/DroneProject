using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WallWithHole : MonoBehaviour
{
    [SerializeField] Transform left, right, top, bottom;
    /// Sizes are in local meters. holeCenter is relative to the wall's center.
    public void Configure(Vector2 wallSize, float thickness, Vector2 holeSize, Vector2 holeCenter)
    {
        float hl = holeCenter.x - holeSize.x / 2f;   // hole left edge
        float hr = holeCenter.x + holeSize.x / 2f;   // hole right edge
        float hb = holeCenter.y - holeSize.y / 2f;   // hole bottom edge
        float ht = holeCenter.y + holeSize.y / 2f;   // hole top edge
        float wl = -wallSize.x / 2f, wr = wallSize.x / 2f;
        float wb = -wallSize.y / 2f, wt = wallSize.y / 2f;

        Set(left, wl, hl, wb, wt, thickness);   // full-height strip left of hole
        Set(right, hr, wr, wb, wt, thickness);   // full-height strip right of hole
        Set(top, hl, hr, ht, wt, thickness);   // above hole
        Set(bottom, hl, hr, wb, hb, thickness);   // below hole
    }

    static void Set(Transform t, float x0, float x1, float y0, float y1, float thickness)
    {
        float w = Mathf.Max(0f, x1 - x0), h = Mathf.Max(0f, y1 - y0);
        t.gameObject.SetActive(w > 0.01f && h > 0.01f);   // hole touching an edge removes that piece
        t.localPosition = new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, 0f);
        t.localScale = new Vector3(w, h, thickness);
    }
}