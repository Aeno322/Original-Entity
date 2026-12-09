using System.Collections;
using System.Collections.Generic;
using Bodycam.Player;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Bodycam.Player.Tests
{
    /// <summary>
    /// Play-mode integration tests. They drive the real Input System (keyboard,
    /// mouse and gamepad) and assert the actual CharacterController / camera state.
    /// Waits use game time because batch-mode frames are extremely short.
    /// </summary>
    public sealed class PlayerControllerPlayModeTests : InputTestFixture
    {
        private const string PrefabPath = "Assets/Prefabs/Player.prefab";
        private const float GroundSpeed = 2.2f;

        private readonly List<GameObject> _created = new List<GameObject>();
        private GameObject _player;
        private CharacterController _controller;
        private PlayerMovement _movement;
        private PlayerCrouch _crouch;
        private PlayerPhysics _physics;
        private PlayerCamera _playerCamera;
        private PlayerInputHandler _input;
        private Transform _cameraPivot;
        private Camera _camera;

        [UnityTearDown]
        public IEnumerator TearDownObjects()
        {
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null)
                    Object.Destroy(_created[i]);
            }

            _created.Clear();
            _player = null;
            _controller = null;
            _movement = null;
            _crouch = null;
            _physics = null;
            _playerCamera = null;
            _input = null;
            _cameraPivot = null;
            _camera = null;

            yield return null;
        }

        [UnityTest]
        public IEnumerator Prefab_HasCompletePlayerHierarchy()
        {
            CreatePlayer();
            yield return WaitForGrounded();

            Assert.IsNotNull(_controller, "CharacterController");
            Assert.IsNotNull(_movement, "PlayerMovement");
            Assert.IsNotNull(_crouch, "PlayerCrouch");
            Assert.IsNotNull(_physics, "PlayerPhysics");
            Assert.IsNotNull(_playerCamera, "PlayerCamera");
            Assert.IsNotNull(_input, "PlayerInputHandler");
            Assert.IsTrue(_input.IsInitialized, "Input actions resolved");
            Assert.AreEqual(1, _player.GetComponentsInChildren<AudioListener>(true).Length, "One AudioListener");
            Assert.IsNotNull(_camera, "Camera");
            Assert.IsTrue(_camera.CompareTag("MainCamera"));
            Assert.GreaterOrEqual(_controller.slopeLimit, 40f);
        }

        [UnityTest]
        public IEnumerator Keyboard_ForwardMovement_Works()
        {
            CreatePlayer();
            yield return WaitForGrounded();

            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            float startZ = _player.transform.position.z;

            Press(keyboard.wKey);
            yield return WaitGameTime(0.6f);
            Release(keyboard.wKey);

            Assert.Greater(_player.transform.position.z - startZ, 0.2f, "Player moved forward");
            Assert.Greater(_movement.PlanarSpeed, 0.1f, "Movement velocity active");
        }

        [UnityTest]
        public IEnumerator DiagonalMovement_DoesNotExceedWalkSpeed()
        {
            CreatePlayer();
            yield return WaitForGrounded();

            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            Set(gamepad.leftStick, new Vector2(1f, 1f));
            yield return WaitGameTime(0.6f);

            Assert.LessOrEqual(_movement.PlanarSpeed, GroundSpeed + 0.15f,
                "Diagonal input must not multiply speed");
            Assert.Greater(_movement.PlanarSpeed, 1.5f);
        }

        [UnityTest]
        public IEnumerator Gamepad_Sprint_MovesFasterThanWalk()
        {
            CreatePlayer();
            yield return WaitForGrounded();

            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            Set(gamepad.leftStick, Vector2.up);
            Press(gamepad.leftStickButton);
            yield return WaitGameTime(1.2f);

            Assert.Greater(_movement.PlanarSpeed, _movement.WalkSpeed + 0.4f, "Sprint reached run speed");
            Assert.Greater(_movement.RunBlend01, 0.4f, "Run blend active");
        }

        [UnityTest]
        public IEnumerator Gamepad_RightStick_RotatesCamera()
        {
            CreatePlayer();
            yield return WaitForGrounded();

            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            float yawBefore = _playerCamera.Yaw;

            Set(gamepad.rightStick, Vector2.right);
            yield return WaitGameTime(0.5f);

            Assert.Greater(Mathf.Abs(_playerCamera.Yaw - yawBefore), 1f, "Yaw changed from stick input");

            Set(gamepad.rightStick, Vector2.zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Mouse_Delta_RotatesCamera()
        {
            CreatePlayer();
            yield return WaitForGrounded();

            Mouse mouse = InputSystem.AddDevice<Mouse>();
            float yawBefore = _playerCamera.Yaw;

            Set(mouse.delta, new Vector2(220f, 0f));
            yield return WaitGameTime(0.1f);

            Assert.Greater(Mathf.Abs(_playerCamera.Yaw - yawBefore), 1f, "Yaw changed from mouse delta");
        }

        [UnityTest]
        public IEnumerator Crouch_LowersControllerAndCamera_ThenStands()
        {
            CreatePlayer();
            yield return WaitForGrounded();

            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            Press(gamepad.buttonEast);
            yield return WaitGameTime(0.5f);

            Assert.IsTrue(_crouch.IsCrouching, "Player is crouched");
            Assert.Less(_controller.height, 1.5f, "Controller height reduced");
            Assert.Less(_cameraPivot.localPosition.y, 1.5f, "Camera height reduced");

            Release(gamepad.buttonEast);
            yield return WaitGameTime(0.7f);

            Assert.IsFalse(_crouch.IsCrouching, "Player stood back up");
            Assert.AreEqual(1.8f, _controller.height, 0.05f, "Controller height restored");
        }

        [UnityTest]
        public IEnumerator Crouch_StandBlocked_UnderLowCeiling()
        {
            CreatePlayer();
            yield return WaitForGrounded();

            // Crouch first, then lower the ceiling over the player. This avoids the
            // CharacterController spawning already overlapping the test geometry.
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            Press(gamepad.buttonEast);
            yield return WaitGameTime(0.5f);

            Assert.IsTrue(_crouch.IsCrouching);

            GameObject ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceiling.name = "TEST_LowCeiling";
            ceiling.transform.position = new Vector3(0f, 1.8f, 0f);
            ceiling.transform.localScale = new Vector3(4f, 0.2f, 4f);
            _created.Add(ceiling);
            yield return null;

            Release(gamepad.buttonEast);
            yield return WaitGameTime(0.7f);

            Assert.IsTrue(_crouch.IsStandBlocked, "Stand-up must be blocked by ceiling");
            Assert.IsTrue(_crouch.IsCrouching, "Player remains crouched");
            Assert.Less(_controller.height, 1.5f);
        }

        [UnityTest]
        public IEnumerator Jump_LeavesGround_ThenLands()
        {
            CreatePlayer();
            yield return WaitForGrounded();

            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            float startY = _player.transform.position.y;

            Press(gamepad.buttonSouth);
            yield return WaitGameTime(0.18f);

            Assert.IsFalse(_physics.IsGrounded, "Player left the ground");
            Assert.Greater(_player.transform.position.y - startY, 0.2f, "Player gained height");

            Release(gamepad.buttonSouth);

            float deadline = Time.time + 4f;
            while (!_physics.IsGrounded && Time.time < deadline)
                yield return null;

            Assert.IsTrue(_physics.IsGrounded, "Player landed again");
            Assert.Less(Time.time, deadline);
        }

        [UnityTest]
        public IEnumerator Jump_IsBlocked_WhileCrouched()
        {
            CreatePlayer();
            yield return WaitForGrounded();

            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            Press(gamepad.buttonEast);
            yield return WaitGameTime(0.5f);

            float startY = _player.transform.position.y;
            Press(gamepad.buttonSouth);
            yield return WaitGameTime(0.3f);

            Assert.IsTrue(_physics.IsGrounded, "No jump while crouched");
            Assert.AreEqual(startY, _player.transform.position.y, 0.08f);
        }

        [UnityTest]
        public IEnumerator Camera_Pitch_IsClamped()
        {
            CreatePlayer();
            yield return WaitForGrounded();

            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            Set(gamepad.rightStick, Vector2.down);
            yield return WaitGameTime(2f);

            Assert.LessOrEqual(_playerCamera.Pitch, 85.01f, "Pitch clamped at max");
            Assert.GreaterOrEqual(_playerCamera.Pitch, -85.01f, "Pitch clamped at min");
            Assert.Greater(_playerCamera.Pitch, 20f, "Pitch actually moved");
        }

        [UnityTest]
        public IEnumerator Bodycam_FovAndOffsets_ReactToSprint()
        {
            CreatePlayer();
            yield return WaitForGrounded();

            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            Set(gamepad.leftStick, Vector2.up);
            Press(gamepad.leftStickButton);
            yield return WaitGameTime(1.4f);

            Assert.Greater(_camera.fieldOfView, 68.5f, "FOV increased while running");

            Transform bodycam = _camera.transform;
            Vector3 localOffset = bodycam.localPosition;
            Assert.Greater(localOffset.magnitude, 0.0001f, "Head bob/handheld offset is active");
        }

        private void CreatePlayer(Vector3? position = null)
        {
            GameObject prefab = null;
#if UNITY_EDITOR
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#endif
            Assert.IsNotNull(prefab, "Player prefab must exist. Run Tools/Bodycam/1. Create Player Prefab.");

            Vector3 spawn = position ?? new Vector3(0f, 0.05f, 0f);
            _player = Object.Instantiate(prefab, spawn, Quaternion.identity);
            _created.Add(_player);

            _controller = _player.GetComponent<CharacterController>();
            _movement = _player.GetComponent<PlayerMovement>();
            _crouch = _player.GetComponent<PlayerCrouch>();
            _physics = _player.GetComponent<PlayerPhysics>();
            _input = _player.GetComponent<PlayerInputHandler>();
            _playerCamera = _player.GetComponentInChildren<PlayerCamera>(true);
            _camera = _player.GetComponentInChildren<Camera>(true);
            _cameraPivot = _playerCamera != null ? _playerCamera.transform : null;

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "TEST_Floor";
            floor.transform.position = new Vector3(0f, -0.1f, 0f);
            floor.transform.localScale = new Vector3(30f, 0.2f, 30f);
            _created.Add(floor);
        }

        private IEnumerator WaitForGrounded()
        {
            float deadline = Time.time + 3f;
            while ((_physics == null || !_physics.IsGrounded) && Time.time < deadline)
                yield return null;

            Assert.IsTrue(_physics != null && _physics.IsGrounded, "Player did not settle on the ground");
        }

        /// <summary>Waits for game-time seconds instead of frame counts.</summary>
        private static IEnumerator WaitGameTime(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
                yield return null;
        }
    }
}
