using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StarterAssets
{
    /// <summary>
    /// Starts the game over from the top, as if it had just been opened, after saved data is erased. The scene is thrown
    /// away, everything the scripts keep in statics is reset, and the scene is loaded again. The start menu opens the game
    /// the same way, so the game starts up just as it would if it had been opened first.
    /// </summary>
    public class GameRestart : MonoBehaviour
    {
        private static bool _restarting;

        public static void Restart() => Load(SceneManager.GetActiveScene().path);

        /// <summary>Leaves this scene and starts another one from the top.</summary>
        public static void Load(string scene)
        {
            if (_restarting) return;
            _restarting = true;

            PauseMenu menu = FindFirstObjectByType<PauseMenu>();
            if (menu != null) menu.Resume();

            // nothing is written over what was just erased while the scene is on its way out
            if (SaveRunner.Instance != null) SaveRunner.Instance.enabled = false;

            GameObject made = new GameObject("Game Restart");
            DontDestroyOnLoad(made);
            made.AddComponent<GameRestart>().StartCoroutine(Run(made, scene));
        }

        private static IEnumerator Run(GameObject self, string scene)
        {
            Scene old = SceneManager.GetActiveScene();

            Scene empty = SceneManager.CreateScene("Restarting");
            SceneManager.SetActiveScene(empty);
            yield return SceneManager.UnloadSceneAsync(old);

            // the screen fade lives outside the scene, so it has to be taken down by hand
            GameObject fade = GameObject.Find("Pass Out Fade");
            if (fade != null) Destroy(fade);

            Time.timeScale = 1.0f;
            AudioListener.pause = false;
            Run(RuntimeInitializeLoadType.SubsystemRegistration);
            Run(RuntimeInitializeLoadType.BeforeSceneLoad);

            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);

            Run(RuntimeInitializeLoadType.AfterSceneLoad);
            _restarting = false;
            Destroy(self);
        }

        // runs this game's own start up methods of one kind again, the same ones Unity runs when the game opens
        private static void Run(RuntimeInitializeLoadType when)
        {
            const BindingFlags any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (System.Type type in typeof(GameRestart).Assembly.GetTypes())
            {
                foreach (MethodInfo method in type.GetMethods(any))
                {
                    RuntimeInitializeOnLoadMethodAttribute mark = method.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
                    if (mark != null && mark.loadType == when) method.Invoke(null, null);
                }
            }
        }
    }
}
