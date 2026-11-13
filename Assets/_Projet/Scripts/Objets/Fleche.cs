using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Flèche : se prend à la main, s'encoche sur un Arc, vole en suivant sa trajectoire
/// et se plante dans ce qu'elle touche si elle va assez vite.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
public class Fleche : MonoBehaviour
{
    public static readonly List<Fleche> Toutes = new List<Fleche>();

    [Tooltip("Arrière de la flèche (ce qui touche la corde).")]
    public Transform queue;
    public float vitesseMinPlanter = 4f;
    public float profondeurPlanter = 0.06f;

    public XRGrabInteractable Grab { get; private set; }
    public Rigidbody Corps { get; private set; }
    public Collider[] Colliders { get; private set; }

    public bool EstTenue => Grab.isSelected;
    public bool EstEncochee => arc != null;
    public IXRSelectInteractor MainQuiTient => Grab.isSelected ? Grab.firstInteractorSelecting : null;

    /// Distance (le long de la flèche) entre le point où la main la tient et la queue.
    public float DistancePriseQueue =>
        (Grab.attachTransform != null ? Grab.attachTransform.localPosition.z : 0f) - queue.localPosition.z;

    Arc arc;
    bool enVol;
    bool vitesseEnAttente;
    Vector3 vitesseATirer;

    void Awake()
    {
        Grab = GetComponent<XRGrabInteractable>();
        Corps = GetComponent<Rigidbody>();
        Colliders = GetComponentsInChildren<Collider>();
        Grab.selectEntered.AddListener(Prise);
        Grab.selectExited.AddListener(Lachee);
    }

    void OnEnable() => Toutes.Add(this);
    void OnDisable() => Toutes.Remove(this);

    void Prise(SelectEnterEventArgs args)
    {
        enVol = false;
        Grab.throwOnDetach = true;
    }

    void Lachee(SelectExitEventArgs args)
    {
        if (arc != null)
            arc.FlecheRelachee(this); // l'arc décide : tirer ou désencocher
        else
            Corps.isKinematic = false; // si elle était plantée, elle retombe
    }

    public void Encocher(Arc nouvelArc)
    {
        arc = nouvelArc;
        Grab.trackPosition = false;  // c'est l'arc qui place la flèche
        Grab.trackRotation = false;
        Grab.throwOnDetach = false;
    }

    public void Desencocher()
    {
        arc = null;
        Grab.trackPosition = true;
        Grab.trackRotation = true;
        if (Grab.isSelected) Grab.throwOnDetach = true;
        else Corps.isKinematic = false;
    }

    /// Place la flèche pour que sa queue soit à « positionQueue ».
    public void Placer(Vector3 positionQueue, Quaternion rotation)
    {
        transform.SetPositionAndRotation(positionQueue - rotation * queue.localPosition, rotation);
    }

    public void Tirer(Vector3 vitesse)
    {
        arc = null;
        Grab.trackPosition = true;
        Grab.trackRotation = true;
        Corps.isKinematic = false;
        Corps.linearVelocity = vitesse;
        Corps.angularVelocity = Vector3.zero;
        vitesseATirer = vitesse;
        vitesseEnAttente = true; // réappliquée au prochain pas physique, au cas où XR la change
        enVol = true;
    }

    void FixedUpdate()
    {
        if (vitesseEnAttente)
        {
            Corps.linearVelocity = vitesseATirer;
            vitesseEnAttente = false;
        }

        // En vol, la flèche pointe dans le sens de sa vitesse.
        if (enVol && Corps.linearVelocity.sqrMagnitude > 1f)
        {
            Corps.angularVelocity = Vector3.zero;
            Corps.MoveRotation(Quaternion.LookRotation(Corps.linearVelocity));
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!enVol) return;
        enVol = false;
        if (collision.relativeVelocity.magnitude < vitesseMinPlanter) return;

        // Se plante.
        Corps.isKinematic = true;
        transform.position += transform.forward * profondeurPlanter;
    }
}
