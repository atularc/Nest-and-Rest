using UnityEngine;

namespace AnimalHomes
{
    /// <summary>All sprites and clips, assigned by the editor SceneBuilder. Nothing is loaded by path at runtime.</summary>
    [CreateAssetMenu(menuName = "Animal Homes/Game Art")]
    public class GameArt : ScriptableObject
    {
        [Header("Animals, index = species id (world * 8 + i)")]
        public Sprite[] animals = new Sprite[24];
        public Sprite[] happy = new Sprite[24];

        [Header("Per world: 0 forest, 1 ocean, 2 space")]
        public Sprite[] sleepCover = new Sprite[3];
        public Sprite[] tangle = new Sprite[3];
        public Sprite[] homes = new Sprite[3];
        public Sprite[] racks = new Sprite[3];
        public Sprite[] ropes = new Sprite[3];
        public Sprite[] wraps = new Sprite[3];   // rope coiled round the bar where each rope hangs
        public Sprite[] knots = new Sprite[3];   // rope-end knot
        public Sprite[] backgrounds = new Sprite[3];
        public AudioClip[] music = new AudioClip[3];

        [Header("Shared")]
        public Sprite knot, coin;
        public Sprite heart, sparkle, leaf, bubble, glowDot;

        [Header("Audio")]
        public AudioClip grab, rattle, clack, thud, chime, cheer, ding, jingle, reveal, tap, swingBack, homeIn;

        /// <summary>World of the level on screen; set by GameController before the board is built.</summary>
        [System.NonSerialized] public int world;

        public Sprite Animal(int id) => animals[Mathf.Clamp(id, 0, animals.Length - 1)];
        public Sprite Happy(int id) => happy[Mathf.Clamp(id, 0, happy.Length - 1)] ? happy[Mathf.Clamp(id, 0, happy.Length - 1)] : Animal(id);
        public T W<T>(T[] a) => a[Mathf.Clamp(world, 0, a.Length - 1)];
    }
}
