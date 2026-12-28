using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Floor.Host
{
    // One code-created camera and one surface. No scene objects or Inspector
    // references to repair after importing the local simulation package.
    [DisallowMultipleComponent]
    public sealed class FloorPlayer : MonoBehaviour, ISurface
    {
        const string SaveKey = "enkel.floor.local.5";
        GameView game;
        Texture2D circle;
        readonly GUIContent label = new GUIContent();
        GUIStyle style;
        UnityEngine.Rect safe;
        float density = 1;
        string focus;
        Vector2 start, previous;
        bool pressed, dragging;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern int FloorReducedMotion();
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern float FloorCanvasWidth();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var host = new GameObject("FLOOR STORIES");
            var camera = host.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Colour(0x1B2F3A,1);
            camera.cullingMask = 0;
            camera.depth = 1;
            host.AddComponent<FloorPlayer>();
        }

        void Awake()
        {
            useGUILayout = false;
            Application.targetFrameRate = 30;
            bool reducedMotion = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            reducedMotion = FloorReducedMotion() == 1;
#endif
            game = new GameView(PlayerPrefs.GetString(SaveKey, PlayerPrefs.GetString("enkel.floor.local.4",
                PlayerPrefs.GetString("enkel.floor.local.1", ""))), reducedMotion);
            game.FitTower = PlayerPrefs.GetInt("enkel.floor.fit", 0) == 1;
            // Alpha-only artwork keeps oval lights, faces and shadows smooth at
            // different display densities. The same texture is reused each frame.
            circle = new Texture2D(96,96,TextureFormat.RGBA32,false);
            var pixels = new Color32[96*96];
            for (int i=0; i<pixels.Length; i++)
            {
                float dx = i%96 - 47.5f, dy = i/96 - 47.5f;
                byte a = (byte)(255*Mathf.Clamp01(48-Mathf.Sqrt(dx*dx+dy*dy)));
                pixels[i] = new Color32(255,255,255,a);
            }
            circle.SetPixels32(pixels);
            circle.wrapMode = TextureWrapMode.Clamp;
            circle.Apply(false,true);
        }

        void Persist()
        {
            if (game==null) return;
            PlayerPrefs.SetString(SaveKey, game.Save());
            PlayerPrefs.SetInt("enkel.floor.fit", game.FitTower ? 1 : 0);
            PlayerPrefs.Save();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) { pressed = false; Persist(); }
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) { pressed = false; Persist(); }
        }

        void OnApplicationQuit() => Persist();
        void OnDestroy() { if (circle != null) Destroy(circle); }

        void Update()
        {
            safe = Screen.safeArea;
            if (safe.width<=0 || safe.height<=0) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            float cssWidth = FloorCanvasWidth();
            density = cssWidth > 0 ? Screen.width/cssWidth : 1;
#else
            density = Application.isMobilePlatform ? Mathf.Clamp(Screen.dpi/160f,1,4) : 1;
#endif
            float dt = Time.unscaledDeltaTime;
            game.Update(dt < .30f ? dt : 0);
            HandleInput();
            if (game.NeedsSave) Persist();
        }

        void PointerAction(Vector2 point, bool down, bool held, bool up)
        {
            point = new Vector2((point.x-safe.xMin)/density,(safe.yMax-point.y)/density);
            if (down)
            {
                focus = null; pressed = true; dragging = false;
                previous = start = point;
            }
            if (!pressed) return;
            if ((held || up) && (dragging || (point-start).sqrMagnitude >= 49))
            {
                dragging = true;
                game.Scroll(previous.y-point.y);
                previous = point;
            }
            if (up)
            {
                if (!dragging) game.Tap(point.x,point.y);
                pressed = false;
            }
        }

        int FocusIndex()
        {
            for (int i=0;i<game.Targets.Count;i++)
                if (game.Targets[i].Id==focus) return i;
            return -1;
        }

        void FocusNext(bool reverse)
        {
            int n=game.Targets.Count;
            if (n==0) return;
            int index=FocusIndex();
            if (index==-1 && reverse) index=0;
            focus=game.Targets[(index+(reverse?-1:1)+n)%n].Id;
        }

        void Activate()
        {
            if (FocusIndex()!=-1) game.Invoke(focus);
            else game.Key(" ");
        }

        void HandleInput()
        {
#if ENABLE_INPUT_SYSTEM
            var pointer = Pointer.current;
            if (pointer != null)
                PointerAction(pointer.position.ReadValue(),pointer.press.wasPressedThisFrame,
                    pointer.press.isPressed,pointer.press.wasReleasedThisFrame);
            var mouse = Mouse.current;
            if (mouse != null && mouse.scroll.ReadValue().y != 0)
                game.Scroll(Mathf.Sign(mouse.scroll.ReadValue().y)*72);
            var k=Keyboard.current;
            if (k==null) return;
            if (k.tabKey.wasPressedThisFrame) FocusNext(k.shiftKey.isPressed);
            if (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) Activate();
            if (k.pKey.wasPressedThisFrame) game.Key("p");
            if (k.escapeKey.wasPressedThisFrame) { game.Key("Escape"); focus=null; }
            if (k.digit1Key.wasPressedThisFrame) game.Key("1");
            if (k.digit2Key.wasPressedThisFrame) game.Key("2");
            if (k.digit3Key.wasPressedThisFrame) game.Key("3");
            if (k.digit4Key.wasPressedThisFrame) game.Key("4");
            if (k.digit5Key.wasPressedThisFrame) game.Key("5");
            if (k.digit6Key.wasPressedThisFrame) game.Key("6");
            if (k.zKey.wasPressedThisFrame) game.Key("z");
            if (k.equalsKey.wasPressedThisFrame || k.numpadPlusKey.wasPressedThisFrame) game.Key("+");
            if (k.minusKey.wasPressedThisFrame || k.numpadMinusKey.wasPressedThisFrame) game.Key("-");
            if (k.upArrowKey.wasPressedThisFrame) game.Key("ArrowUp");
            if (k.downArrowKey.wasPressedThisFrame) game.Key("ArrowDown");
            if (k.leftArrowKey.wasPressedThisFrame) game.Key("ArrowLeft");
            if (k.rightArrowKey.wasPressedThisFrame) game.Key("ArrowRight");
            if (k.homeKey.wasPressedThisFrame) game.Key("Home");
            if (k.endKey.wasPressedThisFrame) game.Key("End");
#elif ENABLE_LEGACY_INPUT_MANAGER
            // A freshly created Unity project can use its legacy backend until
            // Input System has been enabled in Player Settings and restarted.
            PointerAction(Input.mousePosition,Input.GetMouseButtonDown(0),Input.GetMouseButton(0),Input.GetMouseButtonUp(0));
            if (Input.mouseScrollDelta.y!=0) game.Scroll(Input.mouseScrollDelta.y*55);
            if (Input.GetKeyDown(KeyCode.Tab)) FocusNext(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift));
            if (Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.Space)) Activate();
            if (Input.GetKeyDown(KeyCode.P)) game.Key("p");
            if (Input.GetKeyDown(KeyCode.Escape)) { game.Key("Escape"); focus=null; }
            if (Input.GetKeyDown(KeyCode.Alpha1)) game.Key("1");
            if (Input.GetKeyDown(KeyCode.Alpha2)) game.Key("2");
            if (Input.GetKeyDown(KeyCode.Alpha3)) game.Key("3");
            if (Input.GetKeyDown(KeyCode.Alpha4)) game.Key("4");
            if (Input.GetKeyDown(KeyCode.Alpha5)) game.Key("5");
            if (Input.GetKeyDown(KeyCode.Alpha6)) game.Key("6");
            if (Input.GetKeyDown(KeyCode.Z)) game.Key("z");
            if (Input.GetKeyDown(KeyCode.Equals)||Input.GetKeyDown(KeyCode.KeypadPlus)) game.Key("+");
            if (Input.GetKeyDown(KeyCode.Minus)||Input.GetKeyDown(KeyCode.KeypadMinus)) game.Key("-");
            if (Input.GetKeyDown(KeyCode.UpArrow)) game.Key("ArrowUp");
            if (Input.GetKeyDown(KeyCode.DownArrow)) game.Key("ArrowDown");
            if (Input.GetKeyDown(KeyCode.LeftArrow)) game.Key("ArrowLeft");
            if (Input.GetKeyDown(KeyCode.RightArrow)) game.Key("ArrowRight");
            if (Input.GetKeyDown(KeyCode.Home)) game.Key("Home");
            if (Input.GetKeyDown(KeyCode.End)) game.Key("End");
#endif
        }

        void OnGUI()
        {
            if (Event.current.type!=EventType.Repaint || game==null || safe.width<=0 || safe.height<=0) return;
            GUI.BeginGroup(new UnityEngine.Rect(safe.xMin,Screen.height-safe.yMax,safe.width,safe.height));
            try
            {
                game.Draw(this,safe.width/density,safe.height/density);
                int i = FocusIndex();
                if (i!=-1)
                {
                    Hit b=game.Targets[i];
                    for (int k=0;k<2;k++)
                    {
                        int c=k==0?0xFFFFFF:0x061924;
                        float x=b.X+2*k,y=b.Y+2*k,w=b.W-4*k,h=b.H-4*k;
                        Rect(x,y,w,2,c,1,0); Rect(x,y+h-2,w,2,c,1,0);
                        Rect(x,y,2,h,c,1,0); Rect(x+w-2,y,2,h,c,1,0);
                    }
                }
            }
            finally { GUI.EndGroup(); }
        }

        static Color Colour(int rgb,float a) =>
            new Color(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,a);

        UnityEngine.Rect Area(float x,float y,float w,float h) =>
            new UnityEngine.Rect(x*density,y*density,w*density,h*density);

        public void Rect(float x,float y,float w,float h,int rgb,float opacity,float radius)
        {
            GUI.DrawTexture(Area(x,y,w,h),Texture2D.whiteTexture,
                ScaleMode.StretchToFill,true,0,Colour(rgb,opacity),0,radius*density);
        }

        public void Oval(float x,float y,float w,float h,int rgb,float opacity)
        {
            GUI.DrawTexture(Area(x,y,w,h),circle,ScaleMode.StretchToFill,true,0,Colour(rgb,opacity),0,0);
        }

        public void Line(float x1,float y1,float x2,float y2,float thickness,int rgb,float opacity)
        {
            float dx=x2-x1,dy=y2-y1;
            Matrix4x4 original=GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(dy,dx)*Mathf.Rad2Deg,new Vector2(x1*density,y1*density));
            Rect(x1-thickness*.5f,y1-thickness*.5f,Mathf.Sqrt(dx*dx+dy*dy)+thickness,thickness,rgb,opacity,thickness/2);
            GUI.matrix=original;
        }

        public void Text(string value,float x,float y,float size,int rgb,bool bold,int align)
        {
            style ??= new GUIStyle { clipping=TextClipping.Overflow,wordWrap=false };
            style.normal.textColor=Colour(rgb,1);
            style.fontSize=Mathf.Max(6,Mathf.RoundToInt(size*density));
            style.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            style.alignment=align==0?TextAnchor.MiddleCenter:align<0?TextAnchor.MiddleLeft:TextAnchor.MiddleRight;
            label.text=value;
            GUI.Label(Area(x-(align+1)*320,y-24,640,48),label,style);
        }
    }
}
