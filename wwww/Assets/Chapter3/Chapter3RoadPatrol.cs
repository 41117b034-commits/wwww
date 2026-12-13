using UnityEngine;

// These three performers belong to the approach road, including the view from the station.
[DefaultExecutionOrder(4305)]
public sealed class Chapter3RoadPatrol : MonoBehaviour
{
    static readonly Vector3[][] Stops = {
        new[] { new Vector3(-1.45f, 0, .90f), new Vector3(.75f, 0, 2.05f), Vector3.zero },
        new[] { new Vector3(1.70f, 0, .35f), new Vector3(.35f, 0, 1.90f), Vector3.zero },
        new[] { new Vector3(-1.40f, 0, 1.15f), new Vector3(.80f, 0, 2.25f), Vector3.zero }
    };
    readonly Chapter3PathMotor motor = new Chapter3PathMotor { AvoidPeople = true };
    Chapter3Enemy officer;
    Vector3 home;
    int route, next;
    float pause, stalled, idle, clock;

    internal void Initialize(Chapter3Enemy actor, int slot)
    {
        officer = actor;
        route = slot % Stops.Length;
        home = transform.position;
        pause = .12f + .32f * route;
        clock = 1.7f * route;
    }

    void Update()
    {
        if (!officer || !officer.actor.Rig || !officer.combat.RoadPatrolActive(officer))
        {
            idle = 0f;
            return;
        }
        float dt = Time.deltaTime;
        clock += dt;
        var actor = officer.actor;
        Vector3 target = home + Stops[route][next];
        Vector3 delta = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
        if (pause > 0f)
        {
            pause -= dt;
            idle = Mathf.MoveTowards(idle, 1f, 4f * dt);
            return;
        }
        if (delta.sqrMagnitude < .13f * .13f || stalled > 1.6f)
        {
            next = (next + 1) % Stops[route].Length;
            pause = .65f + .23f * ((next + route) % 3);
            stalled = 0f;
            motor.Reset();
            return;
        }

        // Finish turning at a stop before the first walking step.
        Vector3 heading = Vector3.RotateTowards(actor.Rig.Forward, delta.normalized, 2.7f * dt, 0);
        actor.Face(transform.position + heading);
        if (Vector3.Dot(heading, delta.normalized) < .94f) return;
        Vector3 before = transform.position;
        motor.Move(actor, target, .94f + .12f * route);
        stalled = (transform.position - before).sqrMagnitude < .000001f ? stalled + dt : 0f;
        idle = Mathf.MoveTowards(idle, 0f, 4f * dt);
    }

    void LateUpdate()
    {
        if (idle <= 0f || !officer || !officer.actor.Rig || !officer.actor.Rig.Head) return;
        var rig = officer.actor.Rig;
        // The shared pose restores the head before this small look around at a stop.
        rig.Head.rotation = Quaternion.AngleAxis(Mathf.Sin(clock * 1.35f) * 12f * idle, Vector3.up) *
            Quaternion.AngleAxis(Mathf.Sin(clock * 1.9f) * 2.5f * idle, Vector3.Cross(Vector3.up, rig.Forward)) * rig.Head.rotation;
    }
}
