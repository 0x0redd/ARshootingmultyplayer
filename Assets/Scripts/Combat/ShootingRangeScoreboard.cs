using UnityEngine;
using UnityEngine.UI;

namespace VRFps.Combat
{
    /// <summary>
    /// World-space scoreboard for the shooting range (readable in both PC and VR).
    /// </summary>
    public class ShootingRangeScoreboard : MonoBehaviour
    {
        [SerializeField] private Text scoreText;

        private int _score;
        private int _hits;
        private int _bullseyes;
        private int _targetsCleared;

        public void SetScoreText(Text textComponent)
        {
            scoreText = textComponent;
            RefreshDisplay();
        }

        private void Start()
        {
            RefreshDisplay();
        }

        public void RegisterHit(int points, bool isBullseye, bool knockedDown)
        {
            _score += points;
            _hits++;
            if (isBullseye) _bullseyes++;
            if (knockedDown) _targetsCleared++;
            RefreshDisplay();
        }

        public void ResetScore()
        {
            _score = 0;
            _hits = 0;
            _bullseyes = 0;
            _targetsCleared = 0;
            RefreshDisplay();
        }

        private void RefreshDisplay()
        {
            if (scoreText == null) return;
            scoreText.text =
                "SHOOTING RANGE\n" +
                $"SCORE: {_score}\n" +
                $"HITS: {_hits}   |   BULLSEYES: {_bullseyes}\n" +
                $"TARGETS CLEARED: {_targetsCleared}";
        }
    }
}
