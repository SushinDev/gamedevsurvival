using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Takes pictures of things in the editor to use as store icons. Set it up in the Inspector, then press Take Picture on a
    /// shot, or Take All. Each picture is saved as a sprite and, if the shot names a store item or home improvement, set as
    /// its Picture. It only does anything in the editor.
    /// </summary>
    public class IconStudio : MonoBehaviour
    {
        public enum Placement
        {
            [Tooltip("A copy of the subject is stood on the Item Spot")]
            OnItemSpot,
            [Tooltip("The subject is photographed where it is in the scene")]
            WhereItIs
        }

        [Serializable]
        public class Shot
        {
            [Tooltip("The picture's file name")]
            public string Name = "Icon";
            [Tooltip("What to photograph: a prefab, or an object in the scene")]
            public GameObject Subject;
            [Tooltip("Name of the store item or home improvement that gets this picture. Empty just saves the file")]
            public string StoreEntry = "";
            public Placement Place = Placement.OnItemSpot;

            [Header("Framing")]
            [Tooltip("Turns the subject on the spot, on top of the spot's own rotation. Y spins it, X and Z tip it")]
            public Vector3 Rotation;
            [Tooltip("How much of the picture the subject fills, across or up and down, whichever is bigger")]
            [Range(0.1f, 1.2f)] public float Fill = 0.75f;
            [Tooltip("Moves the subject in the picture, as a fraction of its size. 0.1 is a tenth to the right or up")]
            public Vector2 Offset;
            [Tooltip("Look from these angles instead of the View Camera's: X looks down, Y turns around it")]
            public bool OwnViewAngle;
            public Vector2 ViewAngle = new Vector2(15.0f, 55.0f);
            [Tooltip("A lens just for this picture. A wider one stands closer, for things in small rooms. 0 uses the studio's")]
            [Range(0.0f, 90.0f)] public float OwnFieldOfView;

            [Header("Inside (for crates)")]
            [Tooltip("Optional. If the Subject is a crate, it's photographed with this many of these in it")]
            public GameObject Contents;
            [Min(0)] public int ContentsCount;

            [Header("Scene (put back afterwards)")]
            public GameObject[] ShowForShot = new GameObject[0];
            public GameObject[] HideForShot = new GameObject[0];
        }

        [Header("Studio")]
        [Tooltip("Its direction and settings are used for the pictures. It can be left switched off")]
        public Camera ViewCamera;
        [Tooltip("Where subjects are put. Anything already under it is hidden while a picture is taken")]
        public Transform ItemSpot;
        [Tooltip("Optional. The top of this is the floor for subjects: a tall one is lifted so it doesn't sink into it")]
        public Renderer Surface;

        [Header("Pictures")]
        [Tooltip("Gets the pictures. Its items and improvements are matched by each shot's Store Entry")]
        public StoreApp Store;
        public string Folder = "Assets/MyAssets/Textures/Icons";
        [Min(32)] public int Size = 256;
        [Tooltip("The lens. Low is flat, like a product photo; high has more perspective")]
        [Range(5.0f, 90.0f)] public float FieldOfView = 30.0f;

        public List<Shot> Shots = new List<Shot>();
    }
}
