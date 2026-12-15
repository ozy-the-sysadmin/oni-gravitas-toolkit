# NoDrop: a Duplicant carrying a delivery who stops for a short interruption (catching its breath, an emote, a
# cough...) keeps the load and then finishes the delivery. Without the feature the load is dropped where the
# Duplicant stands the moment the interruption begins.
@option:NoDrop
Feature: Keep loads through short stops

  Scenario: A Duplicant keeps its load while it catches its breath
    Given a lab
    And a finished Storage Bin in the lab
    And the Storage Bin is set to store Sandstone
    And 100 kg of Sandstone lie at the right end of the lab
    And a Duplicant in the lab
    When the Duplicant runs short of breath while carrying the Sandstone
    Then the Duplicant delivers the Sandstone to the Storage Bin without dropping it within 180 seconds
