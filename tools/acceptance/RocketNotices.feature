# RocketNotices (Spaced Out): a quiet notice "<rocket> arrived at <place>" when a rocket reaches a destination in space
# (a point of interest or an empty hex, not an asteroid it lands on). Without the feature the game says nothing.
#
# Uses a rocket of the colony in space, or builds one on the surface with Instant Build (engine, Robo-Pilot, nosecone)
# and launches it, removed after; @fresh, as a rocket removed in flight lingers a moment. The rocket is moved to a
# neighbouring empty hex as the end of a one-way flight there.
@option:RocketNotices
Feature: Rocket notices

  @fresh
  Scenario: A notice appears when a rocket reaches its destination in space
    Given a rocket in space
    And the rocket has just reached an empty hex it was sent to
    When 5 seconds of game time pass
    Then a notice says the rocket arrived
