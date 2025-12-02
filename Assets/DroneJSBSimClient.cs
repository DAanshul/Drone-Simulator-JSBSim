using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

public class DroneJSBSimClient : MonoBehaviour
{
    UdpClient recvClient;
    UdpClient sendClient;
    int sendPort = 5052;     // Send controls to server on this port
    int recvPort = 5056;     // Receive telemetry from server on this port

    IPEndPoint remoteEndPoint;
    public Transform model;
    // INPUTS
    float thrust;
    float pitch;
    float roll;
    float yaw;

    // STATE RECEIVED
    Vector3 simPos;
    Vector3 simEuler;

    void Start()
    {
        recvClient = new UdpClient(recvPort);       // receive telemetry
        sendClient = new UdpClient();               
        remoteEndPoint = new IPEndPoint(IPAddress.Parse("127.0.0.1"), sendPort);
        Debug.Log($"[INIT] Listening on port {recvPort}, sending to port {sendPort}");
    }

    void Update()
    {
        HandleInputs();
        SendControls();
        ReceiveState();
        ApplyToDrone();
    }

    void HandleInputs()
    {
        // Thrust: W = +, S = -
        float newThrust = 0f;
        if (Input.GetKey(KeyCode.W)) newThrust = 1f;
        if (Input.GetKey(KeyCode.S)) newThrust = -1f;
        newThrust = Mathf.Clamp(newThrust, -1f, 1f);

        // Roll: A = -, D = +
        float newRoll = 0f;
        if (Input.GetKey(KeyCode.A)) newRoll = -1f;
        if (Input.GetKey(KeyCode.D)) newRoll = 1f;

        // Yaw: Q = -, E = +
        float newYaw = 0f;
        if (Input.GetKey(KeyCode.Q)) newYaw = -1f;
        if (Input.GetKey(KeyCode.E)) newYaw = 1f;

        // Pitch: K = -, L = +
        float newPitch = 0f;
        if (Input.GetKey(KeyCode.K)) newPitch = -1f;
        if (Input.GetKey(KeyCode.L)) newPitch = 1f;

        // Log if any input changed
        if (Mathf.Abs(newThrust - thrust) > 0.01f || 
            Mathf.Abs(newPitch - pitch) > 0.01f || 
            Mathf.Abs(newRoll - roll) > 0.01f || 
            Mathf.Abs(newYaw - yaw) > 0.01f)
        {
            Debug.Log($"[INPUT] T={newThrust:F2} P={newPitch:F2} R={newRoll:F2} Y={newYaw:F2}");
        }
        if(Input.GetKeyDown(KeyCode.J))
        {
          running = true;
        }
        thrust = newThrust;
        pitch = newPitch;
        roll = newRoll;
        yaw = newYaw;
    }

    bool running = false;
    void SendControls()
    {
        ControlMsg msg = new ControlMsg() {
        thrust = thrust,
        pitch = pitch,
        roll = roll,
        yaw = yaw,
        running = running
        };

        try
        {
            string json = JsonUtility.ToJson(msg);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            sendClient.Send(bytes, bytes.Length, remoteEndPoint);
            Debug.Log($"[SEND] {json} → {remoteEndPoint.Address}:{remoteEndPoint.Port}");
        }
        catch (Exception e)
        {
            Debug.LogError($"[ERROR] SendControls failed: {e.Message}");
        }
    }

    void ReceiveState()
    {
        if (recvClient.Available > 0)
        {
            try
            {
                IPEndPoint ep = new IPEndPoint(IPAddress.Any, recvPort);
                byte[] data = recvClient.Receive(ref ep);

                string json = Encoding.UTF8.GetString(data);
                Debug.Log($"[RCV] {json}");
                
                DroneState state = JsonUtility.FromJson<DroneState>(json);

                // Validate state values
                if (float.IsNaN(state.x) || float.IsNaN(state.y) || float.IsNaN(state.z))
                {
                    Debug.LogWarning($"[WARN] Received NaN position: x={state.x}, y={state.y}, z={state.z}");
                    return;
                }
                if (float.IsNaN(state.phi) || float.IsNaN(state.theta) || float.IsNaN(state.psi))
                {
                    Debug.LogWarning($"[WARN] Received NaN rotation: phi={state.phi}, theta={state.theta}, psi={state.psi}");
                    return;
                }

                simPos = new Vector3(state.x, state.z, state.y);
                simEuler = new Vector3(
                    state.phi,
                    state.psi,
                    state.theta
                );
            }
            catch (Exception e)
            {
                Debug.LogError($"[ERROR] ReceiveState failed: {e.Message}");
            }
        }
    }

    void ApplyToDrone()
    {
        if (float.IsNaN(simPos.x) || float.IsNaN(simPos.y) || float.IsNaN(simPos.z))
        {
            Debug.LogWarning("[WARN] Skipping position update: simPos contains NaN");
            return;
        }
        if (float.IsNaN(simEuler.x) || float.IsNaN(simEuler.y) || float.IsNaN(simEuler.z))
        {
            Debug.LogWarning("[WARN] Skipping rotation update: simEuler contains NaN");
            return;
        }

        transform.position = simPos;
        model.rotation = Quaternion.Lerp(model.rotation, Quaternion.Euler(simEuler), .1f);
    }
}

[Serializable]
public class DroneState
{
    public float x, y, z;
    public float phi, theta, psi;
    //public float p, q, r;
}
[Serializable]
public class ControlMsg {
    public float thrust, pitch, roll, yaw;
    public bool running = false;
}

