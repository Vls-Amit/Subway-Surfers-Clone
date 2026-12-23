/**
 * In-browser MediaPipe pose control for Unity WebGL.
 * Modes: Body movement (shoulders) | Face tilt (nose vs ears)
 */
(function () {
  const JUMP_OFFSET = 0.035;
  const CROUCH_OFFSET = 0.14;
  const FACE_TILT_X = 0.028;
  const FACE_NOD_UP = 0.022;
  const FACE_NOD_DOWN = 0.035;
  const HORIZ_COOLDOWN_MS = 120;
  const VERT_COOLDOWN_MS = 200;

  const MODE_BODY = "body";
  const MODE_FACE = "face";

  let poseLandmarker = null;
  let video = null;
  let canvas = null;
  let ctx = null;
  let running = false;
  let gameStarted = false;
  let controlMode = MODE_BODY;
  let xPosIndex = 1;
  let yPosIndex = 1;
  let faceHorizState = "Center";
  let midY = null; // body: shoulder mid Y; face: nose mid Y
  let faceMidX = null;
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

  function setMode(mode) {
    controlMode = mode === MODE_FACE ? MODE_FACE : MODE_BODY;
    // Re-calibrate on next frame when switching modes
    gameStarted = false;
    midY = null;
    faceMidX = null;
    xPosIndex = 1;
    yPosIndex = 1;
    faceHorizState = "Center";
    updateModeLabel();
    if (running) {
      setStatus(
        controlMode === MODE_FACE
          ? "Face mode — tilt head L/R, nod up/down"
          : "Body mode — lean L/R, jump, crouch"
      );
    }
  }

  // --- Body: shoulders vs frame center (notebook style) ---
  function bodyHorizontal(landmarks) {
    const leftX = landmarks[12].x;
    const rightX = landmarks[11].x;
    if (rightX <= 0.5 && leftX <= 0.5) return "Left";
    if (rightX >= 0.5 && leftX >= 0.5) return "Right";
    return "Center";
  }

  function bodyVertical(landmarks) {
    if (midY == null) return "Standing";
    const actualMidY = (landmarks[11].y + landmarks[12].y) / 2;
    if (actualMidY < midY - JUMP_OFFSET) return "Jumping";
    if (actualMidY > midY + CROUCH_OFFSET) return "Crouching";
    return "Standing";
  }

  // --- Face: nose vs ears (tilt / nod) ---
  function faceHorizontal(landmarks) {
    const nose = landmarks[0];
    const leftEar = landmarks[7];
    const rightEar = landmarks[8];
    const earMidX = (leftEar.x + rightEar.x) / 2;
    const base = faceMidX != null ? faceMidX : earMidX;
    const offset = nose.x - base;
    if (offset < -FACE_TILT_X) return "Left";
    if (offset > FACE_TILT_X) return "Right";
    return "Center";
  }

  function faceVertical(landmarks) {
    if (midY == null) return "Standing";
    const noseY = landmarks[0].y;
    if (noseY < midY - FACE_NOD_UP) return "Jumping";
    if (noseY > midY + FACE_NOD_DOWN) return "Crouching";
    return "Standing";
  }

  function calibrate(landmarks) {
    if (controlMode === MODE_FACE) {
      midY = landmarks[0].y;
      faceMidX = (landmarks[7].x + landmarks[8].x) / 2;
    } else {
      midY = (landmarks[11].y + landmarks[12].y) / 2;
      faceMidX = null;
    }
    xPosIndex = 1;
    yPosIndex = 1;
    faceHorizState = "Center";
  }

  function applyHorizontal(horizontal) {
    if (controlMode === MODE_FACE) {
      // Edge-triggered tilt so returning to center re-arms without snapping back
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
    if (!gameStarted) {
      gameStarted = true;
      calibrate(landmarks);
      const unityCanvas = document.getElementById("unity-canvas");
      if (unityCanvas) {
        unityCanvas.setAttribute("tabindex", "1");
        unityCanvas.focus();
      }
    }

    const horizontal =
      controlMode === MODE_FACE ? faceHorizontal(landmarks) : bodyHorizontal(landmarks);
    const posture =
      controlMode === MODE_FACE ? faceVertical(landmarks) : bodyVertical(landmarks);

    applyHorizontal(horizontal);
    applyVertical(posture);
    setStatus(`${controlMode === MODE_FACE ? "Face" : "Body"} · ${horizontal} · ${posture}`);
  }

  function drawOverlay(landmarks) {
    if (!ctx || !canvas || !video) return;
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    ctx.drawImage(video, 0, 0, canvas.width, canvas.height);

    const drawPt = (lm, color, r) => {
      ctx.fillStyle = color;
      ctx.beginPath();
      ctx.arc((1 - lm.x) * canvas.width, lm.y * canvas.height, r, 0, Math.PI * 2);
      ctx.fill();
    };

    if (controlMode === MODE_FACE) {
      drawPt(landmarks[0], "#ffeb3b", 4); // nose
      drawPt(landmarks[7], "#00e5ff", 3);
      drawPt(landmarks[8], "#00e5ff", 3);
    } else {
      drawPt(landmarks[11], "#00e5ff", 4);
      drawPt(landmarks[12], "#00e5ff", 4);
      for (const lm of landmarks) drawPt(lm, "rgba(0,229,255,0.35)", 1.5);
    }

    ctx.strokeStyle = "rgba(255,255,255,0.75)";
    ctx.beginPath();
    ctx.moveTo(canvas.width / 2, 0);
    ctx.lineTo(canvas.width / 2, canvas.height);
    ctx.stroke();

    if (midY != null) {
      ctx.beginPath();
      ctx.moveTo(0, midY * canvas.height);
      ctx.lineTo(canvas.width, midY * canvas.height);
      ctx.stroke();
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
    gameStarted = false;
    midY = null;
    faceMidX = null;
    xPosIndex = 1;
    yPosIndex = 1;
    setStatus(
      controlMode === MODE_FACE
        ? "Face mode — stand in view to start"
        : "Body mode — stand in view to start"
    );
    requestAnimationFrame(predict);

    const btn = document.getElementById("pose-enable");
    if (btn) {
      btn.textContent = "Camera On";
      btn.disabled = true;
      btn.style.opacity = "0.7";
    }
  }

  function buildUI() {
    if (document.getElementById("pose-overlay")) return;

    const overlay = document.createElement("div");
    overlay.id = "pose-overlay";
    overlay.innerHTML = `
      <div style="position:fixed;right:16px;bottom:16px;z-index:9999;
        font-family:system-ui,-apple-system,Segoe UI,Roboto,sans-serif;
        background:rgba(12,16,28,0.78);backdrop-filter:blur(12px);-webkit-backdrop-filter:blur(12px);
        border:1px solid rgba(255,255,255,0.14);
        color:#f8fafc;padding:14px;border-radius:16px;width:272px;
        box-shadow:0 16px 40px rgba(0,0,0,0.5);">
        <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:2px;">
          <div style="font-weight:700;font-size:14px;letter-spacing:0.2px;">Pose Control</div>
          <span style="font-size:10px;padding:2px 7px;border-radius:999px;background:rgba(0,200,83,0.18);color:#69f0ae;font-weight:600;">MediaPipe</span>
        </div>
        <div style="font-size:11px;color:#94a3b8;margin-bottom:10px;">Switch between body or head steering</div>

        <div style="display:flex;gap:6px;margin-bottom:10px;">
          <button type="button" data-mode="body" class="pose-mode-btn" style="flex:1;padding:8px 6px;border:1px solid #00c853;
            border-radius:10px;background:#00c853;color:#052e16;font-weight:700;font-size:12px;cursor:pointer;transition:all .15s;">
            Body
          </button>
          <button type="button" data-mode="face" class="pose-mode-btn" style="flex:1;padding:8px 6px;border:1px solid rgba(255,255,255,0.16);
            border-radius:10px;background:rgba(255,255,255,0.06);color:#e2e8f0;font-weight:600;font-size:12px;cursor:pointer;transition:all .15s;">
            Face Tilt
          </button>
        </div>

        <div style="font-size:11px;color:#cbd5e1;margin-bottom:8px;">
          Active: <span id="pose-mode-label" style="font-weight:700;color:#4ade80;">Body movement</span>
        </div>

        <canvas id="pose-canvas" width="240" height="180"
          style="width:244px;height:180px;background:#0b1120;border:1px solid rgba(255,255,255,0.1);border-radius:10px;transform:scaleX(-1);display:block;"></canvas>
        <div id="pose-status" style="font-size:12px;color:#cbd5e1;margin:8px 0 10px;min-height:32px;line-height:1.35;">
          Choose a mode, then enable camera.
        </div>
        <button id="pose-enable" style="width:100%;padding:10px;border:0;border-radius:10px;
          background:linear-gradient(135deg,#2563eb,#06b6d4);color:#fff;font-weight:700;font-size:13px;cursor:pointer;box-shadow:0 6px 16px rgba(37,99,235,0.35);">Enable Camera</button>
      </div>`;
    document.body.appendChild(overlay);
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
      startPoseControl().catch((err) => {
        console.error(err);
        setStatus("Failed: " + (err && err.message ? err.message : err));
      });
    };
  }

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", buildUI);
  } else {
    buildUI();
  }
})();
