/**
 * In-browser MediaPipe pose control for Unity WebGL.
 * Modes: Body movement (shoulders) | Face tilt (nose vs ears)
 *
 * Includes multi-frame calibration, EMA smoothing, visibility gating,
 * wide deadzones with hysteresis, hold-frame debounce, and a Recalibrate button
 * so standing still in the center never fires false jumps, rolls, or lane changes.
 */
(function () {
  // Calibration & filtering
  const CALIBRATION_FRAMES = 22; // ~0.7–1.0s averaged while holding still
  const SMOOTH_ALPHA = 0.32;     // EMA factor (lower = smoother, less jitter)
  const MIN_VISIBILITY = 0.55;   // ignore occluded / low-confidence landmarks
  const HOLD_FRAMES = 3;         // consecutive frames required to trigger an action

  // Body mode thresholds (relative to calibrated center, normalized frame coords)
  const BODY_SIDE_ENTER = 0.115;
  const BODY_SIDE_EXIT = 0.065;
  const BODY_JUMP_ENTER = 0.085;
  const BODY_JUMP_EXIT = 0.045;
  const BODY_CROUCH_ENTER = 0.145;
  const BODY_CROUCH_EXIT = 0.085;

  // Face mode thresholds (relative to calibrated neutral, normalized by ear distance)
  const FACE_TILT_ENTER = 0.28;
  const FACE_TILT_EXIT = 0.15;
  const FACE_NOD_UP_ENTER = 0.24;
  const FACE_NOD_UP_EXIT = 0.13;
  const FACE_NOD_DOWN_ENTER = 0.30;
  const FACE_NOD_DOWN_EXIT = 0.16;

  // Separate cooldowns so turning and jumping/crouching never block each other
  const HORIZ_COOLDOWN_MS = 180;
  const VERT_COOLDOWN_MS = 320;

  const MODE_BODY = "body";
  const MODE_FACE = "face";

  let poseLandmarker = null;
  let video = null;
  let canvas = null;
  let ctx = null;
  let running = false;
  let controlMode = MODE_BODY;

  // Calibration state
  let calibrating = false;
  let calibSamples = [];
  let baseMidX = 0.5;
  let baseMidY = 0.5;
  let baseFaceScale = 0.14;

  // Smoothed state
  let smoothX = null;
  let smoothY = null;
  let smoothScale = null;

  // Hysteresis + debounce state
  let stableHoriz = "Center";
  let pendingHoriz = "Center";
  let pendingHorizFrames = 0;

  let stableVert = "Standing";
  let pendingVert = "Standing";
  let pendingVertFrames = 0;

  // Game lane & posture tracking
  let xPosIndex = 1; // body mode: 0 left, 1 center, 2 right
  let yPosIndex = 1; // 0 crouch, 1 stand, 2 jump
  let faceHorizState = "Center"; // face mode: edge-triggered

  let lastVideoTime = -1;
  let statusEl = null;
  let modeLabelEl = null;
  let lastHorizAt = 0;
  let lastVertAt = 0;

  function canAct(action) {
    const now = performance.now();
    if (action === "left" || action === "right") {
      return now - lastHorizAt > HORIZ_COOLDOWN_MS;
    }
    return now - lastVertAt > VERT_COOLDOWN_MS;
  }

  function markActed(action) {
    const now = performance.now();
    if (action === "left" || action === "right") {
      lastHorizAt = now;
    } else {
      lastVertAt = now;
    }
  }

  function pressUnity(action) {
    if (!canAct(action)) return false;
    const map = {
      left: "PoseLeft",
      right: "PoseRight",
      up: "PoseUp",
      down: "PoseDown",
    };
    const method = map[action];
    if (!method) return false;

    try {
      if (window.unityInstance) {
        window.unityInstance.SendMessage("Player", method);
        markActed(action);
        return true;
      }
    } catch (err) {
      console.warn("SendMessage failed, falling back to keyboard", err);
    }

    const keyMap = {
      left: { key: "ArrowLeft", code: "ArrowLeft", keyCode: 37 },
      right: { key: "ArrowRight", code: "ArrowRight", keyCode: 39 },
      up: { key: "ArrowUp", code: "ArrowUp", keyCode: 38 },
      down: { key: "ArrowDown", code: "ArrowDown", keyCode: 40 },
    };
    const k = keyMap[action];
    const opts = {
      key: k.key,
      code: k.code,
      keyCode: k.keyCode,
      which: k.keyCode,
      bubbles: true,
      cancelable: true,
      view: window,
    };
    const target = document.getElementById("unity-canvas") || document;
    target.dispatchEvent(new KeyboardEvent("keydown", opts));
    window.dispatchEvent(new KeyboardEvent("keydown", opts));
    setTimeout(() => {
      target.dispatchEvent(new KeyboardEvent("keyup", opts));
      window.dispatchEvent(new KeyboardEvent("keyup", opts));
    }, 50);
    markActed(action);
    return true;
  }

  function setStatus(text) {
    if (statusEl) statusEl.textContent = text;
  }

  function updateModeLabel() {
    if (!modeLabelEl) return;
    modeLabelEl.textContent =
      controlMode === MODE_FACE ? "Face tilt" : "Body movement";
  }

  function startCalibration() {
    calibrating = true;
    calibSamples = [];
    smoothX = null;
    smoothY = null;
    smoothScale = null;
    stableHoriz = "Center";
    pendingHoriz = "Center";
    pendingHorizFrames = 0;
    stableVert = "Standing";
    pendingVert = "Standing";
    pendingVertFrames = 0;
    xPosIndex = 1;
    yPosIndex = 1;
    faceHorizState = "Center";
    if (running) {
      setStatus("Hold still in center — calibrating…");
    }
  }

  function setMode(mode) {
    controlMode = mode === MODE_FACE ? MODE_FACE : MODE_BODY;
    updateModeLabel();
    startCalibration();
  }

  function isVisible(lm) {
    return lm && (lm.visibility == null || lm.visibility >= MIN_VISIBILITY);
  }

  function extractMetrics(landmarks) {
    if (controlMode === MODE_FACE) {
      const nose = landmarks[0];
      const leftEar = landmarks[7];
      const rightEar = landmarks[8];
      if (!isVisible(nose) || !isVisible(leftEar) || !isVisible(rightEar)) {
        return null;
      }
      const earDist = Math.max(0.06, Math.hypot(leftEar.x - rightEar.x, leftEar.y - rightEar.y));
      return { x: nose.x, y: nose.y, scale: earDist };
    }

    const leftShoulder = landmarks[12];
    const rightShoulder = landmarks[11];
    if (!isVisible(leftShoulder) || !isVisible(rightShoulder)) {
      return null;
    }
    return {
      x: (leftShoulder.x + rightShoulder.x) / 2,
      y: (leftShoulder.y + rightShoulder.y) / 2,
      scale: 1,
    };
  }

  function classifyHorizontal(x, scale) {
    const dx = x - baseMidX;
    const enter = controlMode === MODE_FACE ? FACE_TILT_ENTER * scale : BODY_SIDE_ENTER;
    const exit = controlMode === MODE_FACE ? FACE_TILT_EXIT * scale : BODY_SIDE_EXIT;

    if (stableHoriz === "Left") return dx < -exit ? "Left" : "Center";
    if (stableHoriz === "Right") return dx > exit ? "Right" : "Center";
    if (dx < -enter) return "Left";
    if (dx > enter) return "Right";
    return "Center";
  }

  function classifyVertical(y, scale) {
    const dy = y - baseMidY;
    const upEnter = controlMode === MODE_FACE ? FACE_NOD_UP_ENTER * scale : BODY_JUMP_ENTER;
    const upExit = controlMode === MODE_FACE ? FACE_NOD_UP_EXIT * scale : BODY_JUMP_EXIT;
    const downEnter = controlMode === MODE_FACE ? FACE_NOD_DOWN_ENTER * scale : BODY_CROUCH_ENTER;
    const downExit = controlMode === MODE_FACE ? FACE_NOD_DOWN_EXIT * scale : BODY_CROUCH_EXIT;

    if (stableVert === "Jumping") return dy < -upExit ? "Jumping" : "Standing";
    if (stableVert === "Crouching") return dy > downExit ? "Crouching" : "Standing";
    if (dy < -upEnter) return "Jumping";
    if (dy > downEnter) return "Crouching";
    return "Standing";
  }

  function debounceHoriz(candidate) {
    if (candidate === stableHoriz) {
      pendingHoriz = candidate;
      pendingHorizFrames = 0;
      return stableHoriz;
    }
    if (candidate === pendingHoriz) {
      pendingHorizFrames++;
      if (pendingHorizFrames >= HOLD_FRAMES) {
        stableHoriz = candidate;
        pendingHorizFrames = 0;
      }
    } else {
      pendingHoriz = candidate;
      pendingHorizFrames = 1;
    }
    return stableHoriz;
  }

  function debounceVert(candidate) {
    if (candidate === stableVert) {
      pendingVert = candidate;
      pendingVertFrames = 0;
      return stableVert;
    }
    if (candidate === pendingVert) {
      pendingVertFrames++;
      if (pendingVertFrames >= HOLD_FRAMES) {
        stableVert = candidate;
        pendingVertFrames = 0;
      }
    } else {
      pendingVert = candidate;
      pendingVertFrames = 1;
    }
    return stableVert;
  }

  function applyHorizontal(horizontal) {
    if (controlMode === MODE_FACE) {
      // Edge-triggered head tilt: returning to center re-arms without snapping back
      if (horizontal === "Left" && faceHorizState !== "Left") {
        if (pressUnity("left")) faceHorizState = "Left";
      } else if (horizontal === "Right" && faceHorizState !== "Right") {
        if (pressUnity("right")) faceHorizState = "Right";
      } else if (horizontal === "Center" && faceHorizState !== "Center") {
        faceHorizState = "Center";
      }
      return;
    }

    if ((horizontal === "Left" && xPosIndex !== 0) || (horizontal === "Center" && xPosIndex === 2)) {
      if (pressUnity("left")) xPosIndex = Math.max(0, xPosIndex - 1);
    } else if ((horizontal === "Right" && xPosIndex !== 2) || (horizontal === "Center" && xPosIndex === 0)) {
      if (pressUnity("right")) xPosIndex = Math.min(2, xPosIndex + 1);
    }
  }

  function applyVertical(posture) {
    if (posture === "Jumping" && yPosIndex === 1) {
      if (pressUnity("up")) yPosIndex = 2;
    } else if (posture === "Crouching" && yPosIndex === 1) {
      if (pressUnity("down")) yPosIndex = 0;
    } else if (posture === "Standing" && yPosIndex !== 1) {
      yPosIndex = 1;
    }
  }

  function handlePose(landmarks) {
    const raw = extractMetrics(landmarks);
    if (!raw) {
      setStatus("Step clearly into camera view…");
      return;
    }

    if (calibrating) {
      calibSamples.push(raw);
      const pct = Math.min(100, Math.round((calibSamples.length / CALIBRATION_FRAMES) * 100));
      setStatus(`Hold still in center — calibrating ${pct}%`);
      if (calibSamples.length >= CALIBRATION_FRAMES) {
        const sum = calibSamples.reduce(
          (acc, s) => ({ x: acc.x + s.x, y: acc.y + s.y, scale: acc.scale + s.scale }),
          { x: 0, y: 0, scale: 0 }
        );
        const n = calibSamples.length;
        baseMidX = sum.x / n;
        baseMidY = sum.y / n;
        baseFaceScale = sum.scale / n;
        smoothX = baseMidX;
        smoothY = baseMidY;
        smoothScale = baseFaceScale;
        calibrating = false;

        const unityCanvas = document.getElementById("unity-canvas");
        if (unityCanvas) {
          unityCanvas.setAttribute("tabindex", "1");
          unityCanvas.focus();
        }
        setStatus("Ready! Center locked.");
      }
      return;
    }

    // EMA smoothing removes per-frame landmark jitter
    smoothX = smoothX == null ? raw.x : smoothX + SMOOTH_ALPHA * (raw.x - smoothX);
    smoothY = smoothY == null ? raw.y : smoothY + SMOOTH_ALPHA * (raw.y - smoothY);
    smoothScale = smoothScale == null ? raw.scale : smoothScale + 0.15 * (raw.scale - smoothScale);

    const horizontal = debounceHoriz(classifyHorizontal(smoothX, smoothScale));
    const posture = debounceVert(classifyVertical(smoothY, smoothScale));

    applyHorizontal(horizontal);
    applyVertical(posture);
    setStatus(`${controlMode === MODE_FACE ? "Face" : "Body"} · ${horizontal} · ${posture}`);
  }

  function drawOverlay(landmarks) {
    if (!ctx || !canvas || !video) return;
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    ctx.drawImage(video, 0, 0, canvas.width, canvas.height);

    const drawPt = (lm, color, r) => {
      if (!lm) return;
      ctx.fillStyle = color;
      ctx.beginPath();
      ctx.arc((1 - lm.x) * canvas.width, lm.y * canvas.height, r, 0, Math.PI * 2);
      ctx.fill();
    };

    if (controlMode === MODE_FACE) {
      drawPt(landmarks[0], "#ffeb3b", 4);
      drawPt(landmarks[7], "#00e5ff", 3);
      drawPt(landmarks[8], "#00e5ff", 3);
    } else {
      drawPt(landmarks[11], "#00e5ff", 4);
      drawPt(landmarks[12], "#00e5ff", 4);
      for (const lm of landmarks) drawPt(lm, "rgba(0,229,255,0.3)", 1.5);
    }

    // Show calibrated center deadzone box so user can see exact trigger thresholds
    if (!calibrating) {
      const s = smoothScale || baseFaceScale;
      const side = controlMode === MODE_FACE ? FACE_TILT_ENTER * s : BODY_SIDE_ENTER;
      const up = controlMode === MODE_FACE ? FACE_NOD_UP_ENTER * s : BODY_JUMP_ENTER;
      const down = controlMode === MODE_FACE ? FACE_NOD_DOWN_ENTER * s : BODY_CROUCH_ENTER;

      const cx = (1 - baseMidX) * canvas.width;
      const cy = baseMidY * canvas.height;
      const leftX = cx - side * canvas.width;
      const rightX = cx + side * canvas.width;
      const upY = cy - up * canvas.height;
      const downY = cy + down * canvas.height;

      ctx.strokeStyle = "rgba(74, 222, 128, 0.7)";
      ctx.lineWidth = 1.5;
      ctx.strokeRect(leftX, upY, rightX - leftX, downY - upY);

      if (smoothX != null && smoothY != null) {
        ctx.fillStyle = "#4ade80";
        ctx.beginPath();
        ctx.arc((1 - smoothX) * canvas.width, smoothY * canvas.height, 4, 0, Math.PI * 2);
        ctx.fill();
      }
    }
  }

  async function predict() {
    if (!running || !poseLandmarker || !video) return;
    if (video.readyState >= 2 && video.currentTime !== lastVideoTime) {
      lastVideoTime = video.currentTime;
      try {
        const result = poseLandmarker.detectForVideo(video, performance.now());
        if (result.landmarks && result.landmarks.length > 0) {
          const landmarks = result.landmarks[0].map((lm) => ({
            x: 1 - lm.x,
            y: lm.y,
            z: lm.z,
            visibility: lm.visibility,
          }));
          handlePose(landmarks);
          drawOverlay(landmarks);
        } else {
          setStatus("No person detected — step into view");
          if (ctx) ctx.clearRect(0, 0, canvas.width, canvas.height);
        }
      } catch (err) {
        console.warn("pose detect frame error", err);
      }
    }
    requestAnimationFrame(predict);
  }

  async function createLandmarker(delegate) {
    const vision = await import(
      "https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@0.10.14/+esm"
    );
    const { PoseLandmarker, FilesetResolver } = vision;
    const fileset = await FilesetResolver.forVisionTasks(
      "https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@0.10.14/wasm"
    );
    return PoseLandmarker.createFromOptions(fileset, {
      baseOptions: {
        modelAssetPath:
          "https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_lite/float16/1/pose_landmarker_lite.task",
        delegate,
      },
      runningMode: "VIDEO",
      numPoses: 1,
      minPoseDetectionConfidence: 0.65,
      minPosePresenceConfidence: 0.65,
      minTrackingConfidence: 0.65,
    });
  }

  async function startPoseControl() {
    if (running) return;
    setStatus("Loading MediaPipe (browser)…");

    try {
      poseLandmarker = await createLandmarker("GPU");
    } catch (_) {
      setStatus("GPU failed, trying CPU…");
      poseLandmarker = await createLandmarker("CPU");
    }

    video = document.createElement("video");
    video.setAttribute("playsinline", "");
    video.playsInline = true;
    video.muted = true;
    video.autoplay = true;
    video.style.display = "none";
    document.body.appendChild(video);

    const stream = await navigator.mediaDevices.getUserMedia({
      video: { facingMode: "user", width: { ideal: 640 }, height: { ideal: 480 } },
      audio: false,
    });
    video.srcObject = stream;
    await video.play();

    canvas.width = 240;
    canvas.height = 180;
    running = true;
    startCalibration();
    requestAnimationFrame(predict);

    const btn = document.getElementById("pose-enable");
    if (btn) {
      btn.textContent = "Camera On";
      btn.disabled = true;
      btn.style.opacity = "0.7";
    }
    const recalBtn = document.getElementById("pose-recalibrate");
    if (recalBtn) {
      recalBtn.disabled = false;
      recalBtn.style.opacity = "1";
    }
  }

  function buildUI() {
    if (document.getElementById("pose-overlay")) return;

    const isMobile = () => window.innerWidth <= 720;

    // Compact responsive styles so the panel never blocks the game on phone or PC
    if (!document.getElementById("pose-control-styles")) {
      const style = document.createElement("style");
      style.id = "pose-control-styles";
      style.textContent = `
        #pose-toggle-btn {
          position: fixed; right: 12px; bottom: 12px; z-index: 9999;
          display: flex; align-items: center; gap: 6px;
          padding: 9px 14px; border-radius: 999px;
          border: 1px solid rgba(255,255,255,0.22);
          background: rgba(12,16,28,0.82); backdrop-filter: blur(10px); -webkit-backdrop-filter: blur(10px);
          color: #f8fafc; font-family: system-ui,-apple-system,Segoe UI,Roboto,sans-serif;
          font-size: 13px; font-weight: 700; cursor: pointer;
          box-shadow: 0 8px 24px rgba(0,0,0,0.45);
          transition: transform .15s, background .15s;
        }
        #pose-toggle-btn:hover { background: rgba(24,32,52,0.92); transform: translateY(-1px); }
        #pose-toggle-dot {
          width: 8px; height: 8px; border-radius: 50%;
          background: #64748b; display: inline-block;
        }
        #pose-toggle-dot.on { background: #4ade80; box-shadow: 0 0 8px #4ade80; }
        #pose-panel {
          position: fixed; right: 12px; bottom: 12px; z-index: 9999;
          font-family: system-ui,-apple-system,Segoe UI,Roboto,sans-serif;
          background: rgba(12,16,28,0.84); backdrop-filter: blur(12px); -webkit-backdrop-filter: blur(12px);
          border: 1px solid rgba(255,255,255,0.16);
          color: #f8fafc; padding: 12px; border-radius: 16px; width: 256px;
          box-shadow: 0 16px 40px rgba(0,0,0,0.55);
          box-sizing: border-box;
        }
        #pose-panel.collapsed { display: none; }
        #pose-canvas {
          width: 100%; height: auto; aspect-ratio: 4 / 3;
          background: #0b1120; border: 1px solid rgba(255,255,255,0.1);
          border-radius: 10px; transform: scaleX(-1); display: block;
        }
        @media (max-width: 720px) {
          #pose-panel { width: 178px; padding: 9px; border-radius: 12px; right: 8px; bottom: 8px; }
          #pose-toggle-btn { right: 8px; bottom: 8px; padding: 7px 11px; font-size: 12px; }
          #pose-panel .pose-sub { display: none; }
          #pose-status { font-size: 10px !important; min-height: 22px !important; margin: 5px 0 6px !important; }
          #pose-panel button.pose-mode-btn { padding: 5px 4px !important; font-size: 11px !important; }
          #pose-enable, #pose-recalibrate { padding: 7px 6px !important; font-size: 11px !important; }
        }
      `;
      document.head.appendChild(style);
    }

    const overlay = document.createElement("div");
    overlay.id = "pose-overlay";
    overlay.innerHTML = `
      <button id="pose-toggle-btn" type="button" aria-label="Toggle Pose Control">
        <span id="pose-toggle-dot"></span>
        <span>Pose Cam</span>
      </button>
      <div id="pose-panel" class="collapsed">
        <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:4px;">
          <div style="display:flex;align-items:center;gap:6px;">
            <span style="font-weight:700;font-size:13px;">Pose Control</span>
            <span style="font-size:9px;padding:2px 6px;border-radius:999px;background:rgba(0,200,83,0.18);color:#69f0ae;font-weight:600;">MP</span>
          </div>
          <button id="pose-close-btn" type="button" aria-label="Minimize Pose Control"
            style="width:24px;height:24px;border:0;border-radius:8px;background:rgba(255,255,255,0.1);color:#f8fafc;font-size:13px;font-weight:700;cursor:pointer;line-height:1;">−</button>
        </div>
        <div class="pose-sub" style="font-size:11px;color:#94a3b8;margin-bottom:8px;">Stay inside the green box for neutral</div>

        <div style="display:flex;gap:6px;margin-bottom:8px;">
          <button type="button" data-mode="body" class="pose-mode-btn" style="flex:1;padding:7px 6px;border:1px solid #00c853;
            border-radius:9px;background:#00c853;color:#052e16;font-weight:700;font-size:12px;cursor:pointer;transition:all .15s;">
            Body
          </button>
          <button type="button" data-mode="face" class="pose-mode-btn" style="flex:1;padding:7px 6px;border:1px solid rgba(255,255,255,0.16);
            border-radius:9px;background:rgba(255,255,255,0.06);color:#e2e8f0;font-weight:600;font-size:12px;cursor:pointer;transition:all .15s;">
            Face Tilt
          </button>
        </div>

        <div class="pose-sub" style="font-size:11px;color:#cbd5e1;margin-bottom:6px;">
          Active: <span id="pose-mode-label" style="font-weight:700;color:#4ade80;">Body movement</span>
        </div>

        <canvas id="pose-canvas" width="240" height="180"></canvas>
        <div id="pose-status" style="font-size:11px;color:#cbd5e1;margin:7px 0 8px;min-height:28px;line-height:1.3;">
          Choose a mode, then enable camera.
        </div>
        <div style="display:flex;gap:6px;">
          <button id="pose-enable" style="flex:1;padding:9px;border:0;border-radius:9px;
            background:linear-gradient(135deg,#2563eb,#06b6d4);color:#fff;font-weight:700;font-size:12px;cursor:pointer;box-shadow:0 6px 16px rgba(37,99,235,0.35);">Enable Camera</button>
          <button id="pose-recalibrate" disabled style="padding:9px 8px;border:1px solid rgba(255,255,255,0.18);border-radius:9px;
            background:rgba(255,255,255,0.08);color:#e2e8f0;font-weight:600;font-size:11px;cursor:pointer;opacity:0.45;">Reset</button>
        </div>
      </div>`;
    document.body.appendChild(overlay);

    const toggleBtn = document.getElementById("pose-toggle-btn");
    const panel = document.getElementById("pose-panel");
    const closeBtn = document.getElementById("pose-close-btn");
    const dot = document.getElementById("pose-toggle-dot");

    function setExpanded(open) {
      if (open) {
        panel.classList.remove("collapsed");
        toggleBtn.style.display = "none";
      } else {
        panel.classList.add("collapsed");
        toggleBtn.style.display = "flex";
      }
    }

    toggleBtn.addEventListener("click", () => setExpanded(true));
    closeBtn.addEventListener("click", () => setExpanded(false));
    // Start collapsed so the full game is 100% visible on both phones and PCs
    setExpanded(false);

    canvas = document.getElementById("pose-canvas");
    ctx = canvas.getContext("2d");
    statusEl = document.getElementById("pose-status");
    modeLabelEl = document.getElementById("pose-mode-label");

    const buttons = overlay.querySelectorAll(".pose-mode-btn");
    function refreshModeButtons() {
      buttons.forEach((btn) => {
        const active = btn.getAttribute("data-mode") === controlMode;
        btn.style.background = active ? "#00c853" : "rgba(255,255,255,0.06)";
        btn.style.color = active ? "#052e16" : "#e2e8f0";
        btn.style.borderColor = active ? "#00c853" : "rgba(255,255,255,0.16)";
        btn.style.fontWeight = active ? "700" : "600";
      });
    }

    buttons.forEach((btn) => {
      btn.addEventListener("click", () => {
        setMode(btn.getAttribute("data-mode"));
        refreshModeButtons();
      });
    });
    refreshModeButtons();

    document.getElementById("pose-enable").onclick = () => {
      startPoseControl()
        .then(() => {
          if (dot) dot.classList.add("on");
          if (isMobile()) {
            // Keep preview open briefly during calibration, then auto-minimize so game stays visible
            setTimeout(() => {
              if (!calibrating) setExpanded(false);
            }, 3500);
          }
        })
        .catch((err) => {
          console.error(err);
          setStatus("Failed: " + (err && err.message ? err.message : err));
        });
    };

    document.getElementById("pose-recalibrate").onclick = () => {
      if (running) startCalibration();
    };

    // Lightweight touch swipe controls for phones/tablets (works with camera on or off)
    let touchStartX = null;
    let touchStartY = null;
    let touchHandled = false;
    const MIN_SWIPE_PX = 28;

    function fireTouch(action) {
      const prevH = lastHorizAt;
      const prevV = lastVertAt;
      // Allow crisp immediate swipes without waiting on camera cooldown
      lastHorizAt = 0;
      lastVertAt = 0;
      pressUnity(action);
      lastHorizAt = Math.max(lastHorizAt, prevH);
      lastVertAt = Math.max(lastVertAt, prevV);
    }

    document.addEventListener(
      "touchstart",
      (e) => {
        if (e.target && e.target.closest && e.target.closest("#pose-overlay")) return;
        const t = e.changedTouches[0];
        if (!t) return;
        touchStartX = t.clientX;
        touchStartY = t.clientY;
        touchHandled = false;
      },
      { passive: true }
    );

    document.addEventListener(
      "touchmove",
      (e) => {
        if (touchStartX == null || touchHandled) return;
        const t = e.changedTouches[0];
        if (!t) return;
        const dx = t.clientX - touchStartX;
        const dy = t.clientY - touchStartY;
        if (Math.hypot(dx, dy) < MIN_SWIPE_PX) return;
        touchHandled = true;
        if (Math.abs(dx) > Math.abs(dy)) {
          fireTouch(dx > 0 ? "right" : "left");
        } else {
          fireTouch(dy > 0 ? "down" : "up");
        }
      },
      { passive: true }
    );

    document.addEventListener(
      "touchend",
      () => {
        touchStartX = null;
        touchStartY = null;
        touchHandled = false;
      },
      { passive: true }
    );
  }

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", buildUI);
  } else {
    buildUI();
  }
})();
