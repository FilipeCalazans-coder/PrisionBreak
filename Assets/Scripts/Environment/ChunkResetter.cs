using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Garante que todas as moedas, obstáculos e elementos dentro do Chunk 
/// voltem a ficar visíveis e ativos quando o bloco for reaproveitado pelo ObjectPooler.
/// </summary>
public class ChunkResetter : MonoBehaviour
{
    private struct InitialPose
    {
        public Transform target;
        public Vector3 localPosition;
        public Quaternion localRotation;
    }

    // Pose original dos filhos, para quem se move (inimigos) voltar ao lugar quando o bloco e reaproveitado
    private readonly List<InitialPose> initialPoses = new List<InitialPose>();

    private void Awake()
    {
        RecordChildren(transform);
    }

    private void RecordChildren(Transform parent)
    {
        foreach (Transform child in parent)
        {
            initialPoses.Add(new InitialPose
            {
                target = child,
                localPosition = child.localPosition,
                localRotation = child.localRotation
            });
            RecordChildren(child);
        }
    }

    private void OnEnable()
    {
        foreach (InitialPose pose in initialPoses)
        {
            if (pose.target == null) continue;

            // Quem nao se moveu (tilemaps, moedas) fica intocado
            if (pose.target.localPosition == pose.localPosition && pose.target.localRotation == pose.localRotation) continue;

            pose.target.localPosition = pose.localPosition;
            pose.target.localRotation = pose.localRotation;

            Rigidbody2D body = pose.target.GetComponent<Rigidbody2D>();
            if (body != null && body.bodyType != RigidbodyType2D.Static) body.linearVelocity = Vector2.zero;
        }

        // Reativa todos os objetos filhos e subfilhos contidos neste Chunk
        ResetAllChildren(transform);
    }

    /// <summary>
    /// Percorre recursivamente a hierarquia de objetos para reativar cada elemento.
    /// </summary>
    /// <param name="parent">Transform do objeto pai a ser verificado.</param>
    private void ResetAllChildren(Transform parent)
    {
        foreach (Transform child in parent)
        {
            // Reativa o objeto filho (ex: Moeda ou Obstáculo)
            child.gameObject.SetActive(true);

            // Se o filho também tiver outros objetos dentro dele, reativa-os também
            if (child.childCount > 0)
            {
                ResetAllChildren(child);
            }
        }
    }
}