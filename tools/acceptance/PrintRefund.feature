# PrintRefund: Reject All at the Printing Pod keeps part of the pod's charge, so the next Printables come sooner by the
# set share. Without the feature, the next Printables take the full wait.
@option:PrintRefund
Feature: Printing Pod refund on Reject All

  Scenario: Reject All brings the next Printables closer by the refund
    Given the Printing Pod refund is 30 %
    And the Printing Pod has Printables waiting
    When the player rejects all the Printables
    Then the next Printables come 30 % sooner
