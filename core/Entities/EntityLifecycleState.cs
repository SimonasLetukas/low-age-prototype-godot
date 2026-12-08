namespace LowAgeCore.Entities;

public enum EntityLifecycleState
{
    InPlacement, // transient and local to client, available while selecting a valid placement location
    Candidate, // transient and local to client, to wait for the server until planning phase ends
    Placed, // visible for all clients, in process of being paid for so cannot use abilities, but can be attacked
    Completed // visible for all clients and fully functional
}
