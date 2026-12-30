import unittest

from runner_ip import agree, parse


class RunnerIpTests(unittest.TestCase):
    def test_accepts_one_public_ipv4_address(self):
        self.assertEqual(parse("20.61.4.7\n"), "20.61.4.7")

    def test_refuses_everything_else(self):
        for answer in ("", "0.0.0.0", "10.0.0.5", "127.0.0.1", "192.168.1.1", "20.61.4.7 20.61.4.8", "20.61.4.7/8",
                       "2a01:4f8::1", "<html>busy</html>", "20.61.4.7; az group delete", "020.61.4.7", "255.255.255.255"):
            self.assertIsNone(parse(answer), answer)

    def test_needs_two_services_that_agree(self):
        self.assertEqual(agree(["20.61.4.7", "20.61.4.7\n", "3.3.3.3"]), "20.61.4.7")
        self.assertEqual(agree(["", "20.61.4.7", "20.61.4.7"]), "20.61.4.7")
        self.assertIsNone(agree(["20.61.4.7", "3.3.3.3", ""]))
        self.assertIsNone(agree(["20.61.4.7"]))
        self.assertIsNone(agree(["10.0.0.5", "10.0.0.5", "10.0.0.5"]))


if __name__ == "__main__":
    unittest.main()
