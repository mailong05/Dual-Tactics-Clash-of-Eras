"""
Comprehensive Automated Integration Test Suite
IO Cloud & Deep Learning AI Backend Server
Tests all FastAPI endpoints, model inference, multi-task outputs, and persistent SQLite storage.
"""

import os
import sys
import tempfile
import pytest
from fastapi.testclient import TestClient

# Use an isolated temporary SQLite DB for tests so live backend/data/io_cloud.db stays clean
_TEST_DB_DIR = tempfile.mkdtemp(prefix="io_cloud_test_")
os.environ["CLOUD_DB_PATH"] = os.path.join(_TEST_DB_DIR, "test_io_cloud.db")

# Add backend directory to python path
sys.path.insert(0, os.path.abspath(os.path.join(os.path.dirname(__file__), "..")))

from app import app, init_db
from model import ai_director

init_db()
client = TestClient(app)


def test_root_endpoint():
    """Verify service root metadata and online status"""
    response = client.get("/api")
    assert response.status_code == 200
    data = response.json()
    assert data["service"] == "IO Cloud & Deep Learning AI Backend"
    assert data["status"] == "online"
    assert data["docker_container"] is True
    assert data["persistence"] == "sqlite"

    # Root and /dashboard should both serve the rich Web Dashboard HTML
    html_resp = client.get("/")
    assert html_resp.status_code == 200
    assert "<!DOCTYPE html>" in html_resp.text
    assert data["docs_url"] == "/docs"


def test_health_check_and_model_liveness():
    """Verify container health probe and PyTorch model loading"""
    response = client.get("/health")
    assert response.status_code == 200
    data = response.json()
    assert data["status"] == "healthy"
    assert data["model_loaded"] is True
    assert data["checkpoint_loaded"] is True
    assert data["storage"] == "sqlite"
    assert "device" in data
    assert "timestamp" in data


def test_predict_wave_inference_schema():
    """Verify Deep Learning model multi-task prediction structure and probabilities"""
    telemetry = {
        "player_id": "test_player_alpha",
        "round": 4,
        "gold": 250,
        "base_hp": 85,
        "game_mode": "TowerDefense",
        "watchtowers": 3,
        "ballistas": 1,
        "catapults": 1,
        "shamans": 0,
        "tarpits": 1,
        "spiketraps": 2,
        "barricades": 2,
        "avg_survival_sec": 9.2,
        "defense_density": 1.5
    }
    response = client.post("/api/v1/ai/predict-wave", json=telemetry)
    assert response.status_code == 200
    data = response.json()

    assert "model_type" in data
    assert "archetype_weights" in data
    assert "route_bias" in data
    assert "vulnerability_score" in data
    assert "recommended_wave_size" in data
    assert "tactical_rationale" in data

    # Verify probability distributions sum to ~1.0
    archetypes = data["archetype_weights"]
    arch_sum = sum(archetypes.values())
    assert abs(arch_sum - 1.0) < 0.05, f"Archetype weights sum to {arch_sum}, expected ~1.0"
    assert archetypes["Velociraptor_Runner"] >= 0.0
    assert archetypes["Pterodactyl_Flyer"] >= 0.0
    assert archetypes["Ankylosaurus_Tank"] >= 0.0

    routes = data["route_bias"]
    route_sum = sum(routes.values())
    assert abs(route_sum - 1.0) < 0.05, f"Route bias sums to {route_sum}, expected ~1.0"

    assert 0.0 <= data["vulnerability_score"] <= 1.0
    assert data["recommended_wave_size"] >= 6


def test_adaptive_counter_mechanisms():
    """Verify that the AI Director specifically counters player defense choices"""
    # 1. Barricade turtle strategy -> should trigger aerial flyers
    turtle_telemetry = {
        "player_id": "turtle_player",
        "round": 3,
        "gold": 100,
        "base_hp": 100,
        "watchtowers": 0,
        "barricades": 4,
        "spiketraps": 4
    }
    resp_turtle = client.post("/api/v1/ai/predict-wave", json=turtle_telemetry).json()
    assert resp_turtle["archetype_weights"]["Pterodactyl_Flyer"] > 0.25
    assert "Pterodactyl" in resp_turtle["tactical_rationale"] or "bypass" in resp_turtle["tactical_rationale"]

    # 2. Archer tower spam -> should deploy armored tanks (Ankylosaurus)
    archer_telemetry = {
        "player_id": "archer_player",
        "round": 3,
        "gold": 50,
        "base_hp": 100,
        "watchtowers": 5,
        "ballistas": 2,
        "barricades": 0,
        "spiketraps": 0
    }
    resp_archer = client.post("/api/v1/ai/predict-wave", json=archer_telemetry).json()
    assert resp_archer["archetype_weights"]["Ankylosaurus_Tank"] > 0.25
    assert "Ankylosaurus" in resp_archer["tactical_rationale"] or "arrow" in resp_archer["tactical_rationale"]

    # 3. Boss deployment in round 5/8/10
    boss_telemetry = {
        "player_id": "boss_target",
        "round": 8,
        "gold": 300,
        "base_hp": 90
    }
    resp_boss = client.post("/api/v1/ai/predict-wave", json=boss_telemetry).json()
    assert resp_boss["archetype_weights"]["TRex_Boss"] > 0.20
    assert "T-Rex" in resp_boss["tactical_rationale"]

    # 4. Open base (0 walls, 0 traps) -> prioritizes Velociraptor and high vulnerability
    open_telemetry = {
        "player_id": "open_base_player",
        "round": 4,
        "gold": 200,
        "base_hp": 100,
        "watchtowers": 1,
        "barricades": 0,
        "spiketraps": 0
    }
    resp_open = client.post("/api/v1/ai/predict-wave", json=open_telemetry).json()
    assert resp_open["archetype_weights"]["Velociraptor_Runner"] > resp_turtle["archetype_weights"]["Velociraptor_Runner"]
    assert "Căn cứ mở" in resp_open["tactical_rationale"]
    assert resp_open["vulnerability_score"] > resp_turtle["vulnerability_score"]

    # 5. Shamans (Tesla) + Tarpits + NPC Defenders -> triggers dedicated counter rationale
    hybrid_telemetry = {
        "player_id": "hybrid_player",
        "round": 6,
        "gold": 850,
        "base_hp": 35,
        "watchtowers": 1,
        "shamans": 3,
        "tarpits": 2,
        "defenders": 4,
        "barricades": 1,
        "spiketraps": 0
    }
    resp_hybrid = client.post("/api/v1/ai/predict-wave", json=hybrid_telemetry).json()
    assert "Cột Tạo Sét" in resp_hybrid["tactical_rationale"]
    assert "Hắc Ín" in resp_hybrid["tactical_rationale"]
    assert "NPC" in resp_hybrid["tactical_rationale"]


def test_telemetry_stream_logging_and_summary():
    """Verify real-time game telemetry logging and persistent summary retrieval"""
    telemetry = {
        "player_id": "stream_test_user",
        "round": 2,
        "gold": 180,
        "base_hp": 95,
        "game_mode": "TowerDefense",
        "shamans": 2,
        "defenders": 3
    }
    response = client.post("/api/v1/cloud/telemetry", json=telemetry)
    assert response.status_code == 200
    data = response.json()
    assert data["status"] == "logged"
    assert "event_id" in data
    assert data["total_records"] >= 1

    summary_resp = client.get("/api/v1/cloud/telemetry/summary?limit=5")
    assert summary_resp.status_code == 200
    summary = summary_resp.json()
    assert summary["total_records"] >= 1
    assert any(log["player_id"] == "stream_test_user" for log in summary["recent_logs"])


def test_cloud_save_and_load_lifecycle():
    """Verify full cloud save & restore cycle for cross-platform progression"""
    test_player = "player_test_integration_999"
    save_payload = {
        "player_id": test_player,
        "player_name": "Jurassico Master",
        "unlocked_towers": ["Watchtower", "Catapult", "TeslaTower"],
        "unlocked_dinos": ["Velociraptor", "Pterodactyl", "Ankylosaurus"],
        "coins": 1250,
        "highest_wave": 9,
        "selected_mode": "DinoAssault"
    }

    # Save to cloud
    resp_save = client.post("/api/v1/cloud/save", json=save_payload)
    assert resp_save.status_code == 200
    assert resp_save.json()["status"] == "saved"
    assert resp_save.json()["player_id"] == test_player

    # Load back from cloud
    resp_load = client.get(f"/api/v1/cloud/load/{test_player}")
    assert resp_load.status_code == 200
    loaded_data = resp_load.json()
    assert loaded_data["player_id"] == test_player
    assert loaded_data["player_name"] == "Jurassico Master"
    assert loaded_data["coins"] == 1250
    assert loaded_data["highest_wave"] == 9
    assert "TeslaTower" in loaded_data["unlocked_towers"]


def test_leaderboard_submission_and_retrieval():
    """Verify competitive leaderboard ranking and submission"""
    submission = {
        "player_id": "challenger_007",
        "player_name": "Apex Predator",
        "score": 99999,
        "wave_reached": 25,
        "mode": "TowerDefense"
    }
    resp_sub = client.post("/api/v1/cloud/leaderboard/submit", json=submission)
    assert resp_sub.status_code == 200
    assert resp_sub.json()["status"] == "recorded"
    assert resp_sub.json()["rank"] == 1  # Highest score in leaderboard

    # Retrieve top 5
    resp_board = client.get("/api/v1/cloud/leaderboard?limit=5")
    assert resp_board.status_code == 200
    board = resp_board.json()
    assert board["count"] >= 1
    top_player = board["leaderboard"][0]
    assert top_player["player_name"] == "Apex Predator"
    assert top_player["score"] == 99999


def test_remote_liveops_config():
    """Verify live-ops remote configuration sync to game client"""
    response = client.get("/api/v1/cloud/config")
    assert response.status_code == 200
    data = response.json()
    assert "event_name" in data
    assert "gold_multiplier" in data
    assert "dino_speed_multiplier" in data
    assert "boss_health_multiplier" in data
    assert data["gold_multiplier"] > 0


def test_onnx_model_file_integrity():
    """Verify that ONNX export model exists and passes structural validation"""
    import onnx
    onnx_path = os.path.join(os.path.dirname(__file__), "..", "data", "tactics_model.onnx")
    assert os.path.exists(onnx_path), f"ONNX model missing at {onnx_path}"

    model_proto = onnx.load(onnx_path)
    onnx.checker.check_model(model_proto)
    assert len(model_proto.graph.input) == 1
    assert len(model_proto.graph.output) == 3


def test_sqlite_persistence_survives_new_client():
    """Verify SQLite storage persists data on disk across fresh FastAPI TestClient instances"""
    assert os.path.exists(os.environ["CLOUD_DB_PATH"])
    fresh_client = TestClient(app)
    resp = fresh_client.get("/api/v1/cloud/load/player_test_integration_999")
    assert resp.status_code == 200
    assert resp.json()["player_name"] == "Jurassico Master"
    assert resp.json()["coins"] == 1250


def test_account_register_and_login():
    """Verify cross-device Chief account registration and PIN-based login"""
    # 1. Register new Chief account
    reg_payload = {
        "username": "chief_vanlong",
        "pin": "2026",
        "display_name": "Tù Trưởng Văn Long"
    }
    resp_reg = client.post("/api/v1/auth/register", json=reg_payload)
    assert resp_reg.status_code == 200
    assert resp_reg.json()["status"] == "success"
    assert resp_reg.json()["username"] == "chief_vanlong"

    # 2. Duplicate registration should be rejected
    resp_dup = client.post("/api/v1/auth/register", json=reg_payload)
    assert resp_dup.status_code == 200
    assert resp_dup.json()["status"] == "error"

    # 3. Login with wrong PIN should fail
    resp_wrong_pin = client.post("/api/v1/auth/login", json={"username": "chief_vanlong", "pin": "0000"})
    assert resp_wrong_pin.status_code == 200
    assert resp_wrong_pin.json()["status"] == "error"

    # 4. Login with correct PIN should succeed and return save data
    resp_login = client.post("/api/v1/auth/login", json={"username": "chief_vanlong", "pin": "2026"})
    assert resp_login.status_code == 200
    data = resp_login.json()
    assert data["status"] == "success"
    assert data["username"] == "chief_vanlong"
    assert data["display_name"] == "Tù Trưởng Văn Long"
    assert "save_data" in data


def test_dashboard_endpoint():
    """Verify HTML5 Web Dashboard is served with HTTP 200"""
    resp = client.get("/dashboard")
    assert resp.status_code == 200
    assert "text/html" in resp.headers["content-type"]
    assert "DUAL TACTICS: CLASH OF ERAS" in resp.text
    assert "Chart.js" in resp.text


def test_accounts_listing():
    """Verify cloud accounts endpoint returns list of registered chiefs"""
    resp = client.get("/api/v1/cloud/accounts")
    assert resp.status_code == 200
    data = resp.json()
    assert "count" in data
    assert data["count"] >= 1
    assert any(acc["username"] == "chief_vanlong" for acc in data["accounts"])

