"""A robot plays the finished game like a person, by touch, and reports every error.

    python Tools/robot/robot.py <a COPY of the project> <folder for the results> [--unity <Unity.exe>] [--play-only] [--why] [--api d3d12] [--only presets|class]

It builds a Windows program from the copy, with the phone's render settings and without sound, and lets RobotPlayer.cs play it without a
window: title screen, settings, all four touch layouts, the three graphics presets, a fight to the finish with its replay, a title fight with a
round break, a watched fight, the submission class (it taps whatever beats in gold), submissions, training, a career up to the first fight,
six fights in a row (is the memory free again?), and 130 seconds of random taps and swipes.

In the results folder: robot.txt (PASS / FAIL / ERROR lines and the numbers), a picture of every screen, and the logs.
With --why it plays a development build: for every frame that took too long, robot.txt says what the time went into, and shaders.txt lists
every version of a shader that the graphics driver had to prepare while the game was running.

--only presets (or class) plays just that part. With --api d3d12 Windows has the dynamic resolution of an iPhone, and that part also shows what
Builds 007 and 008 did with it on the owner's phone (a corner of the picture stretched over the screen).

Never give it the project itself. It puts two scripts into the copy and changes the copy's settings (its own product name, no sound, the
phone's quality level on Windows). A copy of Assets, Packages and ProjectSettings is enough; its Library is made on the first run.
"""
import argparse
import os
import re
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(HERE))
UNITY = r"C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe"
LOW = getattr(subprocess, "BELOW_NORMAL_PRIORITY_CLASS", 0)  # the computer stays usable meanwhile


def change(path, how):
    with open(path, encoding="utf-8", newline="") as f:
        was = f.read()
    now = how(was.replace("\r\n", "\n"))
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write(now)


def silent(t):
    t = t.replace("m_DisableAudio: 0", "m_DisableAudio: 1")
    assert "m_DisableAudio: 1" in t, "AudioManager.asset: no m_DisableAudio"
    return t


def phone_quality(t):
    """The quality level of the phones is used on Windows, and the one for computers is left out."""
    mobile = t.split("    name: PC")[0]
    if "    excludedTargetPlatforms:\n    - Standalone\n" in mobile:
        t = t.replace("    excludedTargetPlatforms:\n    - Standalone\n", "    excludedTargetPlatforms: []\n", 1)
    if "    - Standalone\n" not in t.split("  m_PerPlatformDefaultQuality")[0]:
        t = t.replace("    excludedTargetPlatforms:\n    - Android\n", "    excludedTargetPlatforms:\n    - Standalone\n    - Android\n", 1)
    t = re.sub(r"(m_PerPlatformDefaultQuality:(?:\n    .*)*?\n    Standalone: )1", r"\g<1>0", t)
    assert "    Standalone: 0" in t, "QualitySettings.asset: Windows does not start on the phone's level"
    return t


def main():
    ap = argparse.ArgumentParser(description="A robot plays the finished game by touch.")
    ap.add_argument("copy"); ap.add_argument("out"); ap.add_argument("--unity", default=UNITY); ap.add_argument("--play-only", action="store_true")
    ap.add_argument("--why", action="store_true", help="find out why frames take long (a development build)")
    ap.add_argument("--api", default="d3d11", choices=["d3d11", "d3d12"]); ap.add_argument("--only", default="", choices=["", "presets", "class"])
    a = ap.parse_args()
    copy, out = os.path.abspath(a.copy), os.path.abspath(a.out)
    if os.path.realpath(copy) == os.path.realpath(PROJECT):
        sys.exit("This is the project itself. Give me a copy of it: the robot changes its settings.")
    if not os.path.isdir(os.path.join(copy, "Assets", "TBC", "Octagon")):
        sys.exit("No copy of the project in " + copy)
    os.makedirs(out, exist_ok=True)
    exe = os.path.join(copy, "Builds", "Robot", "OctagonRobot.exe")

    if not a.play_only:
        shutil.copyfile(os.path.join(HERE, "RobotPlayer.cs"), os.path.join(copy, "Assets", "TBC", "Octagon", "Runtime", "RobotPlayer.cs"))
        shutil.copyfile(os.path.join(HERE, "RobotBuild.cs"), os.path.join(copy, "Assets", "TBC", "Octagon", "Editor", "RobotBuild.cs"))
        change(os.path.join(copy, "ProjectSettings", "AudioManager.asset"), silent)
        change(os.path.join(copy, "ProjectSettings", "QualitySettings.asset"), phone_quality)
        log = os.path.join(out, "build.log")
        done = subprocess.run([a.unity, "-batchmode", "-quit", "-projectPath", copy, "-buildTarget", "Win64",
                               "-executeMethod", "RobotBuild.Build", "-logFile", log], creationflags=LOW, env=dict(os.environ, ROBOT_WHY="1" if a.why else "0", ROBOT_API=a.api))
        if done.returncode != 0:
            sys.exit(f"The build failed (exit {done.returncode}); see {log}")

    done = subprocess.run([exe, "-batchmode", "-screen-width", "1734", "-screen-height", "800", "-screen-fullscreen", "0",
                           "-robot", out, "-robotOnly", a.only or "all", "-logFile", os.path.join(out, "player.log")], creationflags=LOW)
    with open(os.path.join(out, "robot.txt"), encoding="utf-8") as f:
        for line in f:
            if re.search(r"FAIL  |ERROR |RESULT|camera, |T-poses|same view|Build 008 did", line):
                print(line.rstrip()[:260])
    sys.exit(done.returncode)


if __name__ == "__main__":
    main()
