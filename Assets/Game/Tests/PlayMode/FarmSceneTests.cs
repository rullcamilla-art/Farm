using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Farm.Tests
{
    public class FarmSceneTests
    {
        [UnityTest]
        public IEnumerator MouseCanHarvestPlantAndHarvestAgain()
        {
            yield return SceneManager.LoadSceneAsync("Farm");
            yield return null;
            var game = Object.FindAnyObjectByType<FarmController>();
            var camera = Camera.main;
            var field = game.State;
            Assert.AreEqual(16, field.Count);
            Assert.AreEqual(1, Object.FindObjectsByType<CropView>().Length);
            Vector2 Center(int index) => camera.WorldToScreenPoint(game.transform.GetChild(index).position);
            for (int i=0;i<16;i++) Assert.AreEqual(i, game.Pick(Center(i)));
            var mouse = InputSystem.AddDevice<Mouse>();
            IEnumerator Click(int plot)
            {
                var state = new MouseState { position = Center(plot) };
                // Batch-mode editors may discard queued mouse events without a focused Game view.
                InputState.Change(mouse, state, InputUpdateType.Dynamic);
                InputState.Change(mouse, state.WithButton(MouseButton.Left), InputUpdateType.Dynamic);
                Assert.IsTrue(mouse.leftButton.isPressed, "Virtual mouse did not receive the press");
                Assert.AreEqual(plot, game.Pick(mouse.position.ReadValue()));
                InputState.Change(mouse, state.WithButton(MouseButton.Left,false), InputUpdateType.Dynamic);
                yield return null;
            }
            try
            {
                yield return Click(9);
                Assert.AreEqual(1,field.Harvest);
                Assert.AreEqual(2,field.Seeds);
                Assert.AreEqual("2", GameObject.Find("FarmHUD/Seed/Count").GetComponent<Text>().text);
                yield return Click(0);
                Assert.IsFalse(field.IsEmpty(0));
                Assert.AreEqual(1,field.Seeds);
                yield return Click(0);
                Assert.AreEqual(1,field.Harvest);
                yield return new WaitForSecondsRealtime(5.1f);
                yield return Click(0);
                Assert.AreEqual(2,field.Harvest);
                Assert.AreEqual(3,field.Seeds);
                Assert.IsTrue(field.IsEmpty(0));
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
            }
        }
    }
}
