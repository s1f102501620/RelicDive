using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RelicDive
{
    /// <summary>入力ラッパー。新Input Systemと旧Input Managerの両方に対応。</summary>
    public static class In
    {
#if ENABLE_INPUT_SYSTEM
        public static Vector2 Move()
        {
            Vector2 v = Vector2.zero;
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1f;
                if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1f;
            }
            var g = Gamepad.current;
            if (g != null) v += g.leftStick.ReadValue();
            return Vector2.ClampMagnitude(v, 1f);
        }

        /// <summary>0 = なし、1 = マウス（カーソル方向へ攻撃）、2 = キー（近くの敵へ自動で向く）。</summary>
        public static int Attack()
        {
            var m = Mouse.current;
            if (m != null && m.leftButton.isPressed) return 1;
            var k = Keyboard.current;
            if (k != null && (k.jKey.isPressed || k.zKey.isPressed)) return 2;
            var g = Gamepad.current;
            if (g != null && g.buttonWest.isPressed) return 2;
            return 0;
        }

        public static bool Roll()
        {
            var k = Keyboard.current;
            var m = Mouse.current;
            var g = Gamepad.current;
            return (k != null && (k.spaceKey.wasPressedThisFrame || k.leftShiftKey.wasPressedThisFrame))
                || (m != null && m.rightButton.wasPressedThisFrame)
                || (g != null && g.buttonSouth.wasPressedThisFrame);
        }

        public static bool Confirm()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            return (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame))
                || (g != null && g.buttonSouth.wasPressedThisFrame);
        }

        public static bool Pause()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            return (k != null && (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame))
                || (g != null && g.startButton.wasPressedThisFrame);
        }

        public static int Choice()
        {
            var k = Keyboard.current;
            if (k == null) return -1;
            if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) return 0;
            if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) return 1;
            if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) return 2;
            return -1;
        }

        /// <summary>ショップでの購入。</summary>
        public static bool Interact()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            return (k != null && (k.eKey.wasPressedThisFrame || k.fKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame))
                || (g != null && g.buttonNorth.wasPressedThisFrame);
        }

        /// <summary>強化画面を開く。</summary>
        public static bool MetaKey()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            return (k != null && (k.mKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame))
                || (g != null && g.selectButton.wasPressedThisFrame);
        }

        /// <summary>レリックの選び直し。</summary>
        public static bool Reroll()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            return (k != null && k.rKey.wasPressedThisFrame) || (g != null && g.buttonNorth.wasPressedThisFrame);
        }

        public static bool Back()
        {
            var k = Keyboard.current;
            var m = Mouse.current;
            var g = Gamepad.current;
            return (k != null && k.escapeKey.wasPressedThisFrame)
                || (m != null && m.rightButton.wasPressedThisFrame)
                || (g != null && g.buttonEast.wasPressedThisFrame);
        }

        /// <summary>数字キー 1〜9 で 0〜8、押されていなければ -1。</summary>
        public static int Digit()
        {
            var k = Keyboard.current;
            if (k == null) return -1;
            if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) return 0;
            if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) return 1;
            if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) return 2;
            if (k.digit4Key.wasPressedThisFrame) return 3;
            if (k.digit5Key.wasPressedThisFrame) return 4;
            if (k.digit6Key.wasPressedThisFrame) return 5;
            if (k.digit7Key.wasPressedThisFrame) return 6;
            if (k.digit8Key.wasPressedThisFrame) return 7;
            if (k.digit9Key.wasPressedThisFrame) return 8;
            return -1;
        }

        public static Vector2 MousePos()
        {
            var m = Mouse.current;
            return m != null ? m.position.ReadValue() : new Vector2(-1f, -1f);
        }

        public static bool Click()
        {
            var m = Mouse.current;
            return m != null && m.leftButton.wasPressedThisFrame;
        }
#else
        public static Vector2 Move()
        {
            Vector2 v = Vector2.zero;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) v.x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) v.x += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v.y -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v.y += 1f;
            return Vector2.ClampMagnitude(v, 1f);
        }

        public static int Attack()
        {
            if (Input.GetMouseButton(0)) return 1;
            if (Input.GetKey(KeyCode.J) || Input.GetKey(KeyCode.Z)) return 2;
            return 0;
        }

        public static bool Roll()
        {
            return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.LeftShift) || Input.GetMouseButtonDown(1);
        }

        public static bool Confirm() { return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return); }
        public static bool Pause() { return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P); }

        public static int Choice()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) return 0;
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) return 1;
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) return 2;
            return -1;
        }

        public static bool Interact() { return Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Return); }
        public static bool MetaKey() { return Input.GetKeyDown(KeyCode.M) || Input.GetKeyDown(KeyCode.Tab); }
        public static bool Back() { return Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1); }
        public static bool Reroll() { return Input.GetKeyDown(KeyCode.R); }

        public static int Digit()
        {
            for (int i = 0; i < 9; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) return i;
            if (Input.GetKeyDown(KeyCode.Keypad1)) return 0;
            if (Input.GetKeyDown(KeyCode.Keypad2)) return 1;
            if (Input.GetKeyDown(KeyCode.Keypad3)) return 2;
            return -1;
        }

        public static Vector2 MousePos() { return Input.mousePosition; }
        public static bool Click() { return Input.GetMouseButtonDown(0); }
#endif
    }
}
