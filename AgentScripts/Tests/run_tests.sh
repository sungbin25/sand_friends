#!/bin/bash
# 모래알 친구들 회귀 테스트 (Unity 에디터가 이 프로젝트를 열고 있어야 함, Home 장면)
# 사용:  bash AgentScripts/Tests/run_tests.sh            모두
#        bash AgentScripts/Tests/run_tests.sh play       플레이 모드 묶음만 (저장 끔)
#        bash AgentScripts/Tests/run_tests.sh save       저장 묶음만 (A, B, C, 프롤로그 저장)
#        bash AgentScripts/Tests/run_tests.sh Album Dust 이름을 고른 묶음만
# 끝나면 저장을 다시 켜고 테스트용 저장 파일을 지운다.
cd "$(dirname "$0")/../.."
T=AgentScripts/Tests
PLAY_SUITES="Sound Music Interaction WallBond Time Sort Sets Settings Daily Prologue Album Room Touch Phase2 Affection Feature Dust Gift Grab"

util() { mkdir -p Temp; sed "s/\"MODE\"/\"$1\"/" $T/Tools/SaveUtil.cs > Temp/SaveUtil_run.cs; unity command script eval --file Temp/SaveUtil_run.cs --project-path . 2>&1 | tail -1; }
ev() { unity command script eval --file "$1" --project-path . --timeout 180 2>&1; }
play() { unity command editor.playmode start --project-path . >/dev/null 2>&1; sleep 4; }
stop() { unity command editor.playmode stop --project-path . >/dev/null 2>&1; sleep 3; }

run_play() {
  util disable
  for t in "$@"; do
    [ -f "$T/${t}Check.cs" ] || { echo "== $t (없음)"; continue; }
    stop; play
    echo "== $t"; ev "$T/${t}Check.cs" | grep -E "pass=|FAIL|error"
  done
  stop
}

run_save() {
  stop; util clear; play
  echo "== SaveA"; ev $T/SaveCheckA.cs | tail -3
  stop
  echo "== SaveAge"; ev $T/SaveAgeFile.cs | tail -1
  play
  echo "== SaveB"; ev $T/SaveCheckB.cs | grep -E "pass=|FAIL"
  stop; util break; play
  echo "== SaveC"; ev $T/SaveCheckC.cs | grep -E "pass=|FAIL"
  stop; util clear; play
  echo "== PrologueSave"; ev $T/PrologueSaveCheck.cs | grep -E "pass=|FAIL"
  stop
}

case "${1:-all}" in
  all)  run_play $PLAY_SUITES; run_save ;;
  play) run_play $PLAY_SUITES ;;
  save) run_save ;;
  *)    run_play "$@" ;;
esac
util clear
