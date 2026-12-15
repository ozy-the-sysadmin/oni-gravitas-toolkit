# RefuelWhenDisabled: a hand-supplied building that automation switches off (or that has no power) is still supplied
# by Duplicants; it only does not run. Without the feature the game cancels the delivery request while the building is
# not running, so a Coal Generator held off by its automation gets no coal.
@option:RefuelWhenDisabled
Feature: Supply buildings that are switched off

  Scenario: A Coal Generator switched off by automation is still supplied with coal
    Given a lab
    And a finished Coal Generator in the lab
    And 200 kg of loose Coal in the lab
    And a Duplicant in the lab
    When a red automation signal switches the Coal Generator off
    Then Duplicants bring Coal to the switched-off Coal Generator within 3 minutes
