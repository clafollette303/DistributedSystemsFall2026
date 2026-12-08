using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;
using System.Collections.Generic;

public struct ShootRPCParams 
{
	public Vector3 origin;
	public Vector3 direction;
}

public class HelloWorldPlayer : NetworkBehaviour
{
    [SerializeField] InputAction m_moveAction;
	[SerializeField] InputAction m_lookAction;
	[SerializeField] InputAction m_shootAction;
	
    [SerializeField] float moveSpeed = 2.0f;
	[SerializeField] float shootDelay = 0.25f;
	[SerializeField] float currentShootTime = 0.0f;
	[SerializeField] float shootHeight = 1.0f;
	
	[SerializeField] GameObject m_brokenWall;
	[SerializeField] GameObject m_explosionFX;
	[SerializeField] GameObject m_shootFX;
	
	[SerializeField] LayerMask m_layerMask;

    public static Dictionary<ulong, HelloWorldPlayer> m_currentPlayers = new Dictionary<ulong, HelloWorldPlayer>();
	
	public static Queue<ShootRPCParams> m_rpcBuffer = new Queue<ShootRPCParams>();
	
	private Camera m_camera;
	
    public override void OnNetworkSpawn()
    {
		// register client in dictionary
		m_currentPlayers[OwnerClientId] = this;
		
		// handle buffered messages on join
		if (m_rpcBuffer.Count > 0)
		{
			HandleLateJoin();
		}
		
		// enable input once caught up
        if (IsOwner)
        {
            m_moveAction.Enable();
			m_lookAction.Enable();
		    m_shootAction.Enable();
			
			m_camera = Camera.main;
			m_camera.transform.parent = transform;
			m_camera.transform.localPosition = new Vector3(0.5f, 2.0f, -1.0f);
        }
    }

    public void Move()
    {
        // Client input for movement
        Vector2 moveInput = m_moveAction.ReadValue<Vector2>();
		Vector3 move = new Vector3(moveInput.x, 0.0f, moveInput.y);
		
		float lookInput = m_lookAction.ReadValue<float>();

        // Sends update as RPC
        SubmitPositionRequestRpc(move, lookInput);
    }
	
	public void Shoot()
	{
		// Client input for shooting
		float shootInput = m_shootAction.ReadValue<float>();
		
		if (shootInput > 0.0f)
		{
			Vector3 spawnPoint = transform.position + Vector3.up * shootHeight;
			//Instantiate(m_shootFX, spawnPoint, Quaternion.identity);
				
			// Send RPC to shoot at wall
			SubmitShootRequestRpc();
		}
	}
	
	public void HandleLateJoin()
	{
		// create a local version of buffer to avoid emptying original
		Queue<ShootRPCParams> localRpcBuffer = new Queue<ShootRPCParams>(m_rpcBuffer);
		
		while (localRpcBuffer.Count > 0)
		{
			ShootRPCParams p = localRpcBuffer.Dequeue();
			LateUpdateWallRpc(p.origin, p.direction);
		}
	}

    [Rpc(SendTo.Server)]
    private void SubmitPositionRequestRpc(Vector3 move, float lookInput, RpcParams rpcParams = default)
    {
        // Server calculates new position
        transform.position = transform.position + transform.TransformDirection(move) * moveSpeed * Time.deltaTime;
		
		transform.Rotate(0, 90.0f * lookInput * Time.deltaTime, 0.0f);

        // Update client position with RPC
        ClientMoveRpc(transform.position, transform.eulerAngles);
    }
	
	[Rpc(SendTo.Server)]
    private void SubmitShootRequestRpc(RpcParams rpcParams = default)
    {
        // Server handles shooting
		RaycastHit hit;
		
		Vector3 origin = transform.position + Vector3.up * shootHeight;
		Vector3 direction = transform.TransformDirection(Vector3.forward);
		
		if (Physics.Raycast(origin, direction, out hit, Mathf.Infinity, m_layerMask))
		{
			Vector3 spawnPoint = hit.collider.gameObject.transform.position;
			
			Destroy(hit.collider.gameObject);
			Instantiate(m_brokenWall, spawnPoint, Quaternion.identity);
			
			// send rpc to buffer
			ShootRPCParams shootParams;
			shootParams.origin = origin;
			shootParams.direction = direction;
			
			m_rpcBuffer.Enqueue(shootParams);
			
			ClientUpdateWallRpc(origin, direction);
		}
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ClientMoveRpc(Vector3 pos, Vector3 rot)
    {
        if (IsOwner)
        {
            transform.position = pos;
			//m_camera.transform.position = transform.position + (Vector3.up * 2.0f) + (Vector3.forward * -1.0f);
			
			transform.rotation = Quaternion.Euler(rot);
        }
		else 
		{
			m_currentPlayers[OwnerClientId].transform.position = pos;
			m_currentPlayers[OwnerClientId].transform.rotation = Quaternion.Euler(rot);
		}
    }
	
	[Rpc(SendTo.ClientsAndHost)]
    private void ClientUpdateWallRpc(Vector3 origin, Vector3 direction)
    {
		RaycastHit hit;
		if (Physics.Raycast(origin, direction, out hit, Mathf.Infinity, m_layerMask))
		{
			Vector3 spawnPoint = hit.collider.gameObject.transform.position;
			
			//Instantiate(m_brokenWall, spawnPoint, Quaternion.identity);
			Instantiate(m_explosionFX, spawnPoint, Quaternion.identity);
			
			Destroy(hit.collider.gameObject);
		}
    }
	
	[Rpc(SendTo.ClientsAndHost)]
    private void LateUpdateWallRpc(Vector3 origin, Vector3 direction)
    {
		RaycastHit hit;
		if (Physics.Raycast(origin, direction, out hit, Mathf.Infinity, m_layerMask))
		{
			Vector3 spawnPoint = hit.collider.gameObject.transform.position;
			Destroy(hit.collider.gameObject);
		}
    }

    // Update is called once per frame
    void Update()
    {
        if (!IsOwner) return;
    }
}
