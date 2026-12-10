using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// The shelf the old tips of the day are laid out on each morning (TipOfTheDay does the laying out). Notes go flat on top
    /// of the Boards, in rows, filling the first board before moving on to the next. If there are more notes than fit, the
    /// extras go on top of the first ones again.
    /// </summary>
    public class TipShelf : MonoBehaviour
    {
        [Tooltip("The shelf boards the notes are laid on, in the order they're filled. Notes go on top of each one")]
        public List<Renderer> Boards = new List<Renderer>();
        [Tooltip("Space left between notes, and between the notes and the edges of a board, in metres")]
        [Min(0.0f)] public float Gap = 0.03f;
        [Tooltip("Which way someone reading the notes looks, as a compass turn in degrees (0 = looking along +Z, 90 = +X, " +
                 "270 = -X). The notes are laid the way the player would lay them looking that way, so they read the right way up")]
        public float ReadingYaw = 270.0f;

        private struct Spot
        {
            public Vector3 Middle;
            public float Top;
        }

        /// <summary>Lays the notes out flat on the boards, in order.</summary>
        public void LayOut(IList<Item> notes)
        {
            if (notes == null || notes.Count == 0) return;

            Vector3 facing = Quaternion.Euler(0.0f, ReadingYaw, 0.0f) * Vector3.forward;
            // a note placed looking one way reads the right way up from the other side, so they're laid as if placed from behind
            Vector3 layFacing = -facing;

            // the notes are all the same, so the first, turned to lie flat, gives the size of every spot
            Quaternion flat = PlayerInteraction.PlaceRotationFacing(layFacing, Vector3.up, notes[0]);
            notes[0].transform.rotation = flat;
            Bounds size = WorldBounds(notes[0]);

            List<Spot> spots = Spots(size.size, facing);
            if (spots.Count == 0)
            {
                Debug.LogWarning("TipShelf: no boards set (or none big enough for a note), so the old tips can't be laid out.", this);
                return;
            }

            for (int i = 0; i < notes.Count; i++)
            {
                Item note = notes[i];
                if (note == null) continue;

                Spot spot = spots[i % spots.Count];
                // the second time round, on top of the first lot
                float lift = (i / spots.Count) * 0.004f;

                Quaternion rotation = PlayerInteraction.PlaceRotationFacing(layFacing, Vector3.up, note);
                note.transform.rotation = rotation;
                Bounds bounds = WorldBounds(note);
                Vector3 offset = new Vector3(spot.Middle.x - bounds.center.x, spot.Top + 0.002f + lift - bounds.min.y, spot.Middle.z - bounds.center.z);
                note.transform.position += offset;

                Rigidbody body = note.GetComponent<Rigidbody>();
                if (body != null)
                {
                    body.position = note.transform.position;
                    body.rotation = rotation;
                    if (!body.isKinematic)
                    {
                        body.linearVelocity = Vector3.zero;
                        body.angularVelocity = Vector3.zero;
                    }
                }
            }
        }

        // a grid of spots across the top of each board, the notes' long side along the board's short side when that fits.
        // in reading order: the front row first, left to right as the reader sees it
        private List<Spot> Spots(Vector3 note, Vector3 facing)
        {
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            List<Spot> spots = new List<Spot>();
            foreach (Renderer board in Boards)
            {
                if (board == null) continue;
                Bounds b = board.bounds;

                bool alongX = b.size.x >= b.size.z;
                float length = alongX ? b.size.x : b.size.z;
                float depth = alongX ? b.size.z : b.size.x;
                float noteLength = alongX ? note.x : note.z;
                float noteDepth = alongX ? note.z : note.x;

                int across = Mathf.FloorToInt((length - Gap) / (noteLength + Gap));
                int rows = Mathf.FloorToInt((depth - Gap) / (noteDepth + Gap));
                if (across < 1 || rows < 1) continue;

                // centred on the board
                float usedLength = across * noteLength + (across - 1) * Gap;
                float usedDepth = rows * noteDepth + (rows - 1) * Gap;
                Vector3 alongAxis = alongX ? Vector3.right : Vector3.forward;
                Vector3 backAxis = alongX ? Vector3.forward : Vector3.right;
                float alongSign = Vector3.Dot(alongAxis, right) >= 0.0f ? 1.0f : -1.0f;
                float backSign = Vector3.Dot(backAxis, facing) >= 0.0f ? 1.0f : -1.0f;
                for (int r = 0; r < rows; r++)
                {
                    for (int a = 0; a < across; a++)
                    {
                        float along = alongSign * (-usedLength * 0.5f + noteLength * 0.5f + a * (noteLength + Gap));
                        float back = backSign * (-usedDepth * 0.5f + noteDepth * 0.5f + r * (noteDepth + Gap));
                        Vector3 middle = b.center + (alongX ? new Vector3(along, 0.0f, back) : new Vector3(back, 0.0f, along));
                        spots.Add(new Spot { Middle = middle, Top = b.max.y });
                    }
                }
            }
            return spots;
        }

        private static Bounds WorldBounds(Item item)
        {
            Renderer[] renderers = item.GetComponentsInChildren<Renderer>();
            Bounds bounds = new Bounds(item.transform.position, Vector3.zero);
            bool any = false;
            foreach (Renderer r in renderers)
            {
                // the note's text sits on the paper and would only add a sliver
                if (r is MeshRenderer && r.GetComponent<TMPro.TMP_Text>() != null) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return bounds;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1.0f, 0.85f, 0.2f, 0.8f);
            Vector3 facing = Quaternion.Euler(0.0f, ReadingYaw, 0.0f) * Vector3.forward;
            foreach (Renderer board in Boards)
            {
                if (board == null) continue;
                Bounds b = board.bounds;
                Vector3 top = new Vector3(b.center.x, b.max.y, b.center.z);
                Gizmos.DrawWireCube(top, new Vector3(b.size.x, 0.0f, b.size.z));
                // where the reader stands, looking along the arrow
                Gizmos.DrawLine(top - facing * 0.6f, top - facing * 0.1f);
                Gizmos.DrawLine(top - facing * 0.1f, top - facing * 0.2f + Vector3.up * 0.05f);
            }
        }
    }
}
