using UnityEngine;

namespace LGame.Game.Tests
{
    public sealed class FxActivationProbe : MonoBehaviour
    {
        public int EnableCount { get; private set; }

        private void OnEnable()
        {
            EnableCount++;
        }
    }
}
