#!/usr/bin/env python3
"""
Pose controller for Subway Surfer Clon (WebGL / keyboard).

Adapted from:
https://github.com/pengzhangzhi/AI-assisted-subway-surfers
(Playing Subway Surfers Game using Pose Detection.ipynb)

Controls (same as the notebook):
  - Join both hands (~10 frames) to arm control / calibrate
  - Lean left / right  → arrow left / right
  - Jump               → arrow up
  - Crouch             → arrow down

Keep the game browser tab focused. On macOS, grant Accessibility to Terminal.
"""

from math import hypot
from time import time

import cv2
import mediapipe as mp
import pyautogui

mp_pose = mp.solutions.pose
mp_drawing = mp.solutions.drawing_utils

pose_video = mp_pose.Pose(
    static_image_mode=False,
    model_complexity=1,
    min_detection_confidence=0.7,
    min_tracking_confidence=0.7,
)


def detect_pose(image, pose, draw=False):
    output_image = image.copy()
    image_rgb = cv2.cvtColor(image, cv2.COLOR_BGR2RGB)
    results = pose.process(image_rgb)
    if results.pose_landmarks and draw:
        mp_drawing.draw_landmarks(
            image=output_image,
            landmark_list=results.pose_landmarks,
            connections=mp_pose.POSE_CONNECTIONS,
            landmark_drawing_spec=mp_drawing.DrawingSpec(
                color=(255, 255, 255), thickness=3, circle_radius=3
            ),
            connection_drawing_spec=mp_drawing.DrawingSpec(
                color=(49, 125, 237), thickness=2, circle_radius=2
            ),
        )
    return output_image, results


def check_hands_joined(image, results, draw=False):
    height, width, _ = image.shape
    output_image = image.copy()
    lw = results.pose_landmarks.landmark[mp_pose.PoseLandmark.LEFT_WRIST]
    rw = results.pose_landmarks.landmark[mp_pose.PoseLandmark.RIGHT_WRIST]
    left_wrist = (lw.x * width, lw.y * height)
    right_wrist = (rw.x * width, rw.y * height)
    distance = int(
        hypot(left_wrist[0] - right_wrist[0], left_wrist[1] - right_wrist[1])
    )
    joined = distance < 130
    hand_status = "Hands Joined" if joined else "Hands Not Joined"
    color = (0, 255, 0) if joined else (0, 0, 255)
    if draw:
        cv2.putText(
            output_image, hand_status, (10, 30), cv2.FONT_HERSHEY_PLAIN, 2, color, 3
        )
        cv2.putText(
            output_image,
            f"Distance: {distance}",
            (10, 70),
            cv2.FONT_HERSHEY_PLAIN,
            2,
            color,
            3,
        )
    return output_image, hand_status


def check_left_right(image, results, draw=False):
    height, width, _ = image.shape
    output_image = image.copy()
    left_x = int(
        results.pose_landmarks.landmark[mp_pose.PoseLandmark.RIGHT_SHOULDER].x * width
    )
    right_x = int(
        results.pose_landmarks.landmark[mp_pose.PoseLandmark.LEFT_SHOULDER].x * width
    )
    if right_x <= width // 2 and left_x <= width // 2:
        horizontal_position = "Left"
    elif right_x >= width // 2 and left_x >= width // 2:
        horizontal_position = "Right"
    else:
        horizontal_position = "Center"
    if draw:
        cv2.putText(
            output_image,
            horizontal_position,
            (5, height - 10),
            cv2.FONT_HERSHEY_PLAIN,
            2,
            (255, 255, 255),
            3,
        )
        cv2.line(output_image, (width // 2, 0), (width // 2, height), (255, 255, 255), 2)
    return output_image, horizontal_position


def check_jump_crouch(image, results, mid_y=300, draw=False):
    height, width, _ = image.shape
    output_image = image.copy()
    left_y = int(
        results.pose_landmarks.landmark[mp_pose.PoseLandmark.RIGHT_SHOULDER].y * height
    )
    right_y = int(
        results.pose_landmarks.landmark[mp_pose.PoseLandmark.LEFT_SHOULDER].y * height
    )
    actual_mid_y = abs(right_y + left_y) // 2
    lower_bound = mid_y - 15
    upper_bound = mid_y + 100
    if actual_mid_y < lower_bound:
        posture = "Jumping"
    elif actual_mid_y > upper_bound:
        posture = "Crouching"
    else:
        posture = "Standing"
    if draw:
        cv2.putText(
            output_image,
            posture,
            (5, height - 50),
            cv2.FONT_HERSHEY_PLAIN,
            2,
            (255, 255, 255),
            3,
        )
        cv2.line(output_image, (0, mid_y), (width, mid_y), (255, 255, 255), 2)
    return output_image, posture


def main():
    pyautogui.FAILSAFE = False
    camera = cv2.VideoCapture(0)
    camera.set(3, 1280)
    camera.set(4, 960)
    cv2.namedWindow("Pose Control — Subway Surfer Clon", cv2.WINDOW_NORMAL)

    game_started = False
    x_pos_index = 1
    y_pos_index = 1
    mid_y = None
    counter = 0
    num_of_frames = 10
    time1 = 0

    print("Open http://127.0.0.1:8080 and focus the game window.")
    print("Join both hands to start pose control. ESC to quit.")

    while camera.isOpened():
        ok, frame = camera.read()
        if not ok:
            continue

        frame = cv2.flip(frame, 1)
        frame_height, frame_width, _ = frame.shape
        frame, results = detect_pose(frame, pose_video, draw=game_started)

        if results.pose_landmarks:
            if game_started:
                frame, horizontal_position = check_left_right(frame, results, draw=True)
                if (horizontal_position == "Left" and x_pos_index != 0) or (
                    horizontal_position == "Center" and x_pos_index == 2
                ):
                    pyautogui.press("left")
                    x_pos_index -= 1
                elif (horizontal_position == "Right" and x_pos_index != 2) or (
                    horizontal_position == "Center" and x_pos_index == 0
                ):
                    pyautogui.press("right")
                    x_pos_index += 1
            else:
                cv2.putText(
                    frame,
                    "JOIN BOTH HANDS TO START",
                    (5, frame_height - 10),
                    cv2.FONT_HERSHEY_PLAIN,
                    2,
                    (0, 255, 0),
                    3,
                )

            if check_hands_joined(frame, results)[1] == "Hands Joined":
                counter += 1
                if counter == num_of_frames:
                    if not game_started:
                        game_started = True
                        left_y = int(
                            results.pose_landmarks.landmark[
                                mp_pose.PoseLandmark.RIGHT_SHOULDER
                            ].y
                            * frame_height
                        )
                        right_y = int(
                            results.pose_landmarks.landmark[
                                mp_pose.PoseLandmark.LEFT_SHOULDER
                            ].y
                            * frame_height
                        )
                        mid_y = abs(right_y + left_y) // 2
                        print("Pose control armed. Focus the game browser tab.")
                    counter = 0
            else:
                counter = 0

            if mid_y is not None:
                frame, posture = check_jump_crouch(frame, results, mid_y, draw=True)
                if posture == "Jumping" and y_pos_index == 1:
                    pyautogui.press("up")
                    y_pos_index += 1
                elif posture == "Crouching" and y_pos_index == 1:
                    pyautogui.press("down")
                    y_pos_index -= 1
                elif posture == "Standing" and y_pos_index != 1:
                    y_pos_index = 1
        else:
            counter = 0

        time2 = time()
        if time2 - time1 > 0:
            fps = 1.0 / (time2 - time1)
            cv2.putText(
                frame,
                f"FPS: {int(fps)}",
                (10, 30),
                cv2.FONT_HERSHEY_PLAIN,
                2,
                (0, 255, 0),
                3,
            )
        time1 = time2

        cv2.imshow("Pose Control — Subway Surfer Clon", frame)
        if (cv2.waitKey(1) & 0xFF) == 27:
            break

    camera.release()
    cv2.destroyAllWindows()


if __name__ == "__main__":
    main()
